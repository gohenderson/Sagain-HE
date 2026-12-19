// Ported from net/sf/saxon/expr/instruct/SimpleNodeConstructor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The base of instructions that construct nodes with no children: text, comment, processing
/// instruction, namespace and attribute nodes. The value comes from <see cref="Select"/>.
/// </summary>
internal abstract class SimpleNodeConstructor : Instruction
{
    /// <summary>Creates the instruction, with an empty value.</summary>
    protected SimpleNodeConstructor()
    {
        SelectOp = new Operand(this, Literal.MakeEmptySequence(), OperandRole.SingleAtomic);
    }

    /// <summary>The operand holding the expression that gives the value.</summary>
    public Operand SelectOp { get; }

    /// <summary>The expression that gives the node's value.</summary>
    public Expression Select
    {
        get => SelectOp.ChildExpression;
        set => SelectOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => [SelectOp];

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => true;

    /// <inheritdoc/>
    public override bool AlwaysCreatesNewNodes => true;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => Select.Cardinality;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        base.ComputeSpecialProperties() | StaticProperty.SingleDocumentNodeset;

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <summary>The checks of the instruction's own kind, made at type checking.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">The static context item type.</param>
    public abstract void LocalTypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType);

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        TypeCheckChildren(visitor, contextInfo);
        LocalTypeCheck(visitor, contextInfo);
        var th = visitor.Configuration.TypeHierarchy;
        if (Select is ValueOf vo)
        {
            var valSelect = vo.Select;
            if (th.IsSubType(valSelect.ItemType, BuiltInAtomicType.String) &&
                !Value.Cardinality.AllowsMany(valSelect.Cardinality))
            {
                Select = valSelect;
            }
        }
        if (Select.IsCallOn<String_1>())
        {
            var arg = ((SystemFunctionCall)Select).GetArg(0);
            if (ReferenceEquals(arg.ItemType, BuiltInAtomicType.UntypedAtomic) && !Value.Cardinality.AllowsMany(arg.Cardinality))
            {
                Select = arg;
            }
        }
        else if (Select is CastExpression cast && ReferenceEquals(cast.TargetType, BuiltInAtomicType.String))
        {
            var arg = cast.BaseExpression;
            if (ReferenceEquals(arg.ItemType, BuiltInAtomicType.UntypedAtomic) && !Value.Cardinality.AllowsMany(arg.Cardinality))
            {
                Select = arg;
            }
        }
        AdoptChildExpression(Select);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        OptimizeChildren(visitor, contextInfo);
        if (Select.IsCallOn<String_1>())
        {
            var sf = (SystemFunctionCall)Select;
            var th = visitor.Configuration.TypeHierarchy;
            if (th.IsSubType(sf.GetArg(0).ItemType, BuiltInAtomicType.String) &&
                !Value.Cardinality.AllowsMany(sf.GetArg(0).Cardinality))
            {
                Select = sf.GetArg(0);
            }
        }
        return this;
    }

    /// <summary>Writes the node, given its value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="output">Where to write it.</param>
    /// <param name="context">The dynamic context.</param>
    public abstract void ProcessValue(UnicodeString value, IOutputter output, IXPathContext context);

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var contentItem = Select.MakeElaborator().ElaborateForItem()(context);
        UnicodeString content;
        if (contentItem is null)
        {
            content = EmptyUnicodeString.Instance;
        }
        else
        {
            content = CheckContent(contentItem.UnicodeStringValue, context);
        }
        var o = new Orphan(context.Configuration);
        o.SetNodeKind((short)ItemType.PrimitiveType);
        o.SetStringValue(content);
        o.SetNodeName(EvaluateNodeName(context));
        return o;
    }

    /// <summary>Checks the node's value, giving it perhaps changed (for example with leading whitespace removed).</summary>
    /// <param name="data">The value.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">The value isn't allowed.</exception>
    public virtual UnicodeString CheckContent(UnicodeString data, IXPathContext context) => data;

    /// <summary>The node's name, or null for a node with none.</summary>
    /// <param name="context">The dynamic context.</param>
    public virtual INodeName? EvaluateNodeName(IXPathContext context) => null;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => SingletonIterator.MakeIterator(EvaluateItem(context));

    /// <summary>Whether the result only goes into the content of another node being
    /// constructed (see <see cref="ExpressionTool.IsLocalConstructor"/>).</summary>
    public bool IsLocal => ExpressionTool.IsLocalConstructor(this);
}
