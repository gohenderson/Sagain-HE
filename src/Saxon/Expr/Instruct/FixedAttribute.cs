// Ported from net/sf/saxon/expr/instruct/FixedAttribute.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>An instruction that constructs an attribute whose name is known statically.</summary>
internal sealed class FixedAttribute : AttributeCreator
{
    private readonly INodeName _nodeName;

    /// <summary>Creates the instruction.</summary>
    /// <param name="nodeName">The attribute's name.</param>
    /// <param name="validationAction">The validation action (<see cref="Validation"/>).</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    public FixedAttribute(INodeName nodeName, int validationAction, ISimpleType? schemaType)
    {
        _nodeName = nodeName ?? throw new ArgumentNullException(nameof(nodeName));
        SchemaType = schemaType;
        ValidationAction = validationAction;
        Options = ReceiverOption.None;
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslAttribute;

    /// <inheritdoc/>
    public override string ExpressionName => "att";

    /// <summary>The attribute's name.</summary>
    public INodeName AttributeName => _nodeName;

    /// <summary>Gives a trace listener the attribute's name.</summary>
    /// <param name="consumer">Takes each property.</param>
    public override void GatherProperties(Action<string, object?> consumer) =>
        (consumer ?? throw new ArgumentNullException(nameof(consumer)))("name", AttributeName);

    /// <inheritdoc/>
    public override void LocalTypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (_nodeName.Equals(StandardNames.XmlIdName) && !Select.IsCallOn<NormalizeSpace_1>())
        {
            Select = SystemFunction.MakeCall("normalize-space", RetainedStaticContext, Select);
        }
        if (SchemaType is not null || ValidationAction == Validation.Strict || ValidationAction == Validation.Lax)
        {
            throw new NotSupportedException("Validating constructed attributes needs a schema (Saxon-EE)");
        }
        if (Select is StringLiteral sl)
        {
            var special = false;
            foreach (var c in sl.Stringify())
            {
                if (c < 33 || c > 126 || c == '<' || c == '>' || c == '&' || c == '"' || c == '\'')
                {
                    special = true;
                    break;
                }
            }
            if (!special)
            {
                SetNoSpecialChars();
            }
        }
    }

    /// <summary>The fingerprint of the attribute's name.</summary>
    public int AttributeFingerprint => _nodeName.Fingerprint;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new FixedAttribute(_nodeName, ValidationAction, SchemaType);
        ExpressionTool.CopyLocationInfo(this, exp);
        exp.Select = Select.Copy(rebindings);
        exp.SetInstruction(IsInstruction);
        return exp;
    }

    /// <inheritdoc/>
    public override INodeName? EvaluateNodeName(IXPathContext context) => _nodeName;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        var o = (Orphan)base.EvaluateItem(context)!;
        ValidateOrphanAttribute(o, context);
        return o;
    }

    /// <inheritdoc/>
    public override string ToShortString() => "attr{" + _nodeName.DisplayName + "=...}";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new FixedAttributeElaborator();

    private sealed class FixedAttributeElaborator : SimpleNodePushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (FixedAttribute)Expression;
            var name = expr._nodeName;
            var loc = expr.Location;
            var options = expr.Options;
            var collapse = name.Equals(StandardNames.XmlIdName);
            if (collapse || expr.SchemaType is not null ||
                expr.ValidationAction == Validation.Strict || expr.ValidationAction == Validation.Lax)
            {
                var contentEval = expr.Select.MakeElaborator().ElaborateForUnicodeString(true);
                return (output, context) =>
                {
                    var content = contentEval(context)!;
                    var ann = expr.Validate(name, content, context);
                    if (collapse)
                    {
                        content = Whitespace.CollapseWhitespace(content);
                    }
                    try
                    {
                        output.Attribute(name, ann, content.ToString(), loc, options);
                    }
                    catch (XPathException err) when (StackGuard.PassOn(DynamicError(loc, err, context)))
                    {
                        throw;
                    }
                    return null;
                };
            }
            var stringEval = expr.Select.MakeElaborator().ElaborateForString(true);
            return (output, context) =>
            {
                var content = stringEval(context)!;
                try
                {
                    output.Attribute(name, BuiltInAtomicType.UntypedAtomic, content, loc, options);
                }
                catch (XPathException err) when (StackGuard.PassOn(DynamicError(loc, err, context)))
                {
                    throw;
                }
                return null;
            };
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (FixedAttribute)Expression;
            if (expr.SchemaType is not null || expr.ValidationAction == Validation.Strict || expr.ValidationAction == Validation.Lax)
            {
                var superEval = base.ElaborateForItem();
                return context =>
                {
                    var o = (Orphan)superEval(context)!;
                    expr.ValidateOrphanAttribute(o, context);
                    return o;
                };
            }
            return base.ElaborateForItem();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("att", this);
        output.EmitAttribute("name", _nodeName.DisplayName);
        if (!_nodeName.StructuredQName.HasUri(NamespaceUri.Null))
        {
            output.EmitAttribute("nsuri", _nodeName.StructuredQName.NamespaceUri.ToString());
        }
        if (ValidationAction != Validation.Skip && ValidationAction != Validation.ByType)
        {
            output.EmitAttribute("validation", Validation.Describe(ValidationAction));
        }
        if (SchemaType is { } type)
        {
            output.EmitAttribute("type", type.StructuredQName);
        }
        if (IsLocal)
        {
            output.EmitAttribute("flags", "l");
        }
        Select.Export(output);
        output.EndElement();
    }
}
