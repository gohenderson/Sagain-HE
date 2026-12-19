// Ported from net/sf/saxon/expr/Atomizer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Ma.Arrays;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Atomizes a sequence: replaces each node by its typed value (and, when they're ported, each
/// array by its members' atomized values), as <c>fn:data()</c> does.
/// </summary>
/// <remarks>
/// Not ported: JNodes (XPath 4.0) and schema-typed content beyond untyped and simple types
/// (Saxon-EE).
/// </remarks>
internal sealed class Atomizer : UnaryExpression
{
    /// <summary>Node kinds whose typed value is always a string.</summary>
    public static readonly UType StringKinds = UType.Namespace.Union(UType.Comment).Union(UType.Pi);

    /// <summary>Node kinds whose typed value is always untyped atomic.</summary>
    public static readonly UType UntypedKinds = UType.Text.Union(UType.Document);

    /// <summary>Node kinds whose typed value is untyped atomic if the node is untyped.</summary>
    public static readonly UType UntypedIfUntypedKinds =
        UType.Text.Union(UType.Element).Union(UType.Document).Union(UType.Attribute);

    private bool _untyped;        // Whether the nodes being atomized are known to be untyped.
    private bool _singleValued;   // Whether every atomized node gives a single atomic value.
    private IItemType? _operandItemType;
    private readonly Func<RoleDiagnostic>? _roleSupplier;

    /// <summary>Creates an atomizer.</summary>
    /// <param name="sequence">The sequence to atomize.</param>
    /// <param name="role">Describes the sequence's role, for error messages, or null.</param>
    public Atomizer(Expression sequence, Func<RoleDiagnostic>? role)
        : base(sequence)
    {
        _roleSupplier = role;
        sequence.SetFlattened(true);
    }

    /// <summary>Makes an atomizer, unless the sequence is a literal that is already atomic.</summary>
    /// <param name="sequence">The sequence to atomize.</param>
    /// <param name="roleSupplier">Describes the sequence's role, for error messages, or null.</param>
    public static Expression MakeAtomizer(Expression sequence, Func<RoleDiagnostic>? roleSupplier) =>
        sequence is Literal { GroundedValue: IAtomicSequence } ? sequence : new Atomizer(sequence, roleSupplier);

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.AtomicSequence;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | WatchMethod;

    /// <summary>The operand's item type.</summary>
    public IItemType OperandItemType => _operandItemType ??= BaseExpression.ItemType;

    /// <summary>Simplifies the operand; a literal operand with no nodes needs no atomizing.</summary>
    public override Expression Simplify()
    {
        _untyped = !PackageData.IsSchemaAware;
        ComputeSingleValued(Configuration.TypeHierarchy);
        var operand = BaseExpression.Simplify();
        if (operand is Literal literal)
        {
            var val = literal.GroundedValue;
            if (val is AtomicValue)
            {
                return operand;
            }
            var iter = val.Iterate();
            for (var i = iter.Next(); i is not null; i = iter.Next())
            {
                if (i is INodeInfo)
                {
                    return this;
                }
                if (i is IFunctionItem function)
                {
                    if (function.IsArray)
                    {
                        return this;
                    }
                    if (function.IsMap)
                    {
                        throw new XPathException(ExpandMessage("Cannot atomize a map (" + i.ToShortString() + ")"))
                            .WithErrorCode("FOTY0013")
                            .AsTypeError()
                            .WithLocation(Location);
                    }
                    throw new XPathException(ExpandMessage("Cannot atomize a function item"))
                        .WithErrorCode("FOTY0013")
                        .AsTypeError()
                        .WithLocation(Location);
                }
            }
            // if all items in the sequence are atomic (they generally will be, since this is
            // done at compile time), then return the sequence
            return operand.Copy(new RebindingMap());
        }
        if (operand is Instruct.ValueOf valueOf &&
            !Event.ReceiverOption.Contains(valueOf.Options, Event.ReceiverOption.DisableEscaping))
        {
            // XSLT users tend to use ValueOf unnecessarily
            return valueOf.ConvertToCastAsString();
        }
        BaseExpression = operand;
        return this;
    }

    /// <summary>
    /// Type-checks the operand; the atomizer goes if the operand is already atomic, and it's a
    /// type error if the operand can't be atomized.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <exception cref="XPathException">The operand can't be atomized (FOTY0012 or FOTY0013).</exception>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.TypeCheck(visitor, contextInfo);
        _untyped |= !visitor.StaticContext.PackageData.IsSchemaAware;
        var th = visitor.Configuration.TypeHierarchy;
        ComputeSingleValued(th);
        ResetLocalStaticProperties();
        var operandType = OperandItemType;
        if (th.IsSubType(operandType, BuiltInAtomicType.AnyAtomic))
        {
            return BaseExpression;
        }
        if (!operandType.IsAtomizable)
        {
            XPathException err;
            if (operandType is IFunctionItemType)
            {
                var thing = operandType is Ma.Map.MapType ? "map" : "function item";
                err = new XPathException(ExpandMessage("Cannot atomize a " + thing))
                    .WithErrorCode("FOTY0013");
            }
            else if (operandType is XNodeType && visitor.StaticContext.PackageData.IsSchemaAware)
            {
                err = new XPathException(
                    ExpandMessage("Cannot atomize an element that is defined in the schema to have element-only content"))
                    .WithErrorCode("FOTY0012");
            }
            else
            {
                err = new XPathException(ExpandMessage("Cannot atomize a value of type " + operandType))
                    .WithErrorCode("FOTY0012");
            }
            throw err.AsTypeError().WithLocation(Location);
        }
        BaseExpression.SetFlattened(true);
        return this;
    }

    private void ComputeSingleValued(TypeHierarchy th)
    {
        // (JNodes, which can atomize to several values too, aren't ported yet.)
        if (th.Relationship(OperandItemType, Ma.Arrays.ArrayItemType.AnyArrayType) != Affinity.Disjoint)
        {
            _singleValued = false;
            return;
        }
        _singleValued = _untyped;
        if (!_singleValued)
        {
            var nodeType = BaseExpression.ItemType;
            if (nodeType is XNodeType xnodeType)
            {
                if (!nodeType.UType.Overlaps(UType.Element.Union(UType.Attribute)))
                {
                    _singleValued = true;
                }
                else if (IsSingleValuedSchemaType(xnodeType.ContentType))
                {
                    // Bug 5803
                    _singleValued = true;
                }
            }
        }
    }

    private static bool IsSingleValuedSchemaType(ISchemaType st)
    {
        if (ReferenceEquals(st, Untyped.Instance))
        {
            return true;
        }
        if (st is ISimpleType sim)
        {
            if (sim.IsAtomicType)
            {
                return true;
            }
            if (sim.IsListType)
            {
                return false;
            }
            if (sim.IsUnionType)
            {
                return ((IUnionType)sim).IsPlainType;
            }
            return false; // can't happen? - fail safe
        }
        // (Complex types with simple content need a schema: Saxon-EE.)
        return false;
    }

    private string ExpandMessage(string message) =>
        _roleSupplier is null
            ? message
            : message + ". Found while atomizing the " + _roleSupplier().Message + " in {" + ToShortString() +
              "} on line " + Location.LineNumber.ToString(CultureInfo.InvariantCulture);

    /// <summary>Optimizes the operand; the atomizer goes if the operand is atomic.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var exp = base.Optimize(visitor, contextInfo);
        if (ReferenceEquals(exp, this))
        {
            var th = visitor.Configuration.TypeHierarchy;
            var operand = BaseExpression;
            if (th.IsSubType(operand.ItemType, BuiltInAtomicType.AnyAtomic))
            {
                return operand;
            }
            if (operand is Instruct.ValueOf valueOf &&
                !Event.ReceiverOption.Contains(valueOf.Options, Event.ReceiverOption.DisableEscaping))
            {
                // XSLT users tend to use ValueOf unnecessarily
                var cast = valueOf.ConvertToCastAsString();
                return cast.Optimize(visitor, contextInfo);
            }
            if (operand is LetExpression or ForExpression)
            {
                // replace data(let $x := y return z) by (let $x := y return data(z))
                var assignation = (Assignation)operand;
                assignation.Action = new Atomizer(assignation.Action, _roleSupplier);
                return operand.Optimize(visitor, contextInfo);
            }
            if (operand is Instruct.Choose choose)
            {
                // replace data(if x then y else z) by (if x then data(y) else data(z)
                choose.AtomizeActions();
                return operand.Optimize(visitor, contextInfo);
            }
            if (operand is Instruct.Block block)
            {
                // replace data((x,y,z)) by (data(x), data(y), data(z)), as some of the atomizers
                // may prove to be redundant
                var children = block.Operanda;
                var atomizedChildren = new Expression[children.Count];
                for (var i = 0; i < children.Count; i++)
                {
                    atomizedChildren[i] = new Atomizer(children[i].ChildExpression, _roleSupplier);
                }
                var newBlock = new Instruct.Block(atomizedChildren);
                return newBlock.TypeCheck(visitor, contextInfo).Optimize(visitor, contextInfo);
            }
            if (_untyped && operand is AxisExpression axis && !axis.IsContextPossiblyUndefined)
            {
                var name = GetRequiredAttributeName(axis.NodeTest);
                if (name is not null)
                {
                    var ag = new AttributeGetter(new FingerprintedQName(name, visitor.Configuration.NamePool));
                    ExpressionTool.CopyLocationInfo(this, ag);
                    return ag;
                }
            }
            if (_untyped && operand is SimpleStepExpression sse && sse.AxisStep.Axis == AxisInfo.Attribute)
            {
                var name = GetRequiredAttributeName(sse.AxisStep.NodeTest);
                if (name is not null)
                {
                    var ag = new AttributeGetter(new FingerprintedQName(name, visitor.Configuration.NamePool));
                    ExpressionTool.CopyLocationInfo(this, ag);
                    return new SlashExpression(sse.Start, ag);
                }
            }
        }
        return exp;
    }

    private static StructuredQName? GetRequiredAttributeName(Pattern.NodeTest.INodeTest? nodeTest) =>
        nodeTest is Pattern.NodeTest.INamedXNodePredicate p && p.NodeKind == SaxonType.Attribute && p.IsFingerprintSufficient
            ? p.MatchingNodeName
            : null;

    /// <summary>Whether the nodes being atomized are known to be untyped.</summary>
    public bool IsUntyped => _untyped;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties();
        p &= ~StaticProperty.NodesetProperties;
        return p | StaticProperty.NoNodesNewlyCreated;
    }

    /// <inheritdoc/>
    public override void ResetLocalStaticProperties()
    {
        base.ResetLocalStaticProperties();
        _operandItemType = null;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var copy = new Atomizer(BaseExpression.Copy(rebindings), _roleSupplier)
        {
            _untyped = _untyped,
            _singleValued = _singleValued,
        };
        ExpressionTool.CopyLocationInfo(this, copy);
        return copy;
    }

    // xsl:message's termination and fn:error's error pass through unchanged, as in the Java.
    // So does a stack overflow, which must stay the kind of error that a try expression doesn't catch.
    private static bool KeepsItsOwnMessage(XPathException e) =>
        e is Instruct.TerminationException or Functions.Error.UserDefinedXPathException or XPathException.StackOverflow;

    private XPathException AddRole(XPathException e, IXPathContext context) =>
        new XPathException(ExpandMessage(e.Message))
            .WithErrorCode(e.ErrorCodeQName)
            .WithLocation(e.Location)
            .WithXPathContext(context)
            .MaybeWithLocation(Location);

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        // The new error is thrown after the catch block, not in it (StackGuard)
        XPathException error;
        try
        {
            var @base = BaseExpression.Iterate(context);
            return GetAtomizingIterator(@base, _untyped && _operandItemType is INodeTest);
        }
        catch (XPathException e) when (_roleSupplier is not null && !KeepsItsOwnMessage(e))
        {
            error = e;
        }
        throw AddRole(error, context);
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            _operandItemType = BaseExpression.ItemType;
            return GetAtomizedItemType(BaseExpression, _untyped);
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.AnyAtomic.Intersection(ItemType.UType);

    /// <summary>The item type of the atomized value of an expression.</summary>
    /// <param name="operand">The expression.</param>
    /// <param name="alwaysUntyped">Whether nodes are known to be untyped.</param>
    public static IItemType GetAtomizedItemType(Expression operand, bool alwaysUntyped)
    {
        if (operand is null)
        {
            throw new ArgumentNullException(nameof(operand));
        }
        var @in = operand.ItemType;
        if (@in.IsPlainType)
        {
            return @in;
        }
        if (@in is INodeTest)
        {
            var kinds = @in.UType;
            if (alwaysUntyped)
            {
                // Some node kinds always have a typed value that is a string.
                if (StringKinds.Subsumes(kinds))
                {
                    return BuiltInAtomicType.String;
                }
                // Some node kinds are always untyped atomic; some are untyped atomic if the node is untyped.
                if (UntypedIfUntypedKinds.Subsumes(kinds))
                {
                    return BuiltInAtomicType.UntypedAtomic;
                }
            }
            else if (UntypedKinds.Subsumes(kinds))
            {
                return BuiltInAtomicType.UntypedAtomic;
            }
            return @in.AtomizedItemType;
        }
        if (@in is DotNetExternalObjectType)
        {
            return @in.AtomizedItemType;
        }
        if (@in is ArrayItemType arrayType)
        {
            return arrayType.MemberType.PrimaryType.AtomizedItemType ?? ErrorType.Instance;
        }
        if (@in is IFunctionItemType)
        {
            return ErrorType.Instance;
        }
        return BuiltInAtomicType.AnyAtomic;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        var @in = OperandItemType;
        var operand = BaseExpression;
        if (_singleValued)
        {
            return operand.Cardinality;
        }
        if (_untyped && @in is INodeTest)
        {
            return operand.Cardinality;
        }
        if (Value.Cardinality.AllowsMany(operand.Cardinality))
        {
            return StaticProperty.AllowsZeroOrMore;
        }
        if (@in.IsPlainType)
        {
            return operand.Cardinality;
        }
        if (@in is XNodeType xnode && xnode.ContentType.IsAtomicType)
        {
            return operand.Cardinality;
        }
        return StaticProperty.AllowsZeroOrMore;
    }

    /// <summary>An iterator over the atomized values of a sequence.</summary>
    /// <param name="base">The sequence.</param>
    /// <param name="oneToOne">Whether each item is known to atomize to exactly one value.</param>
    public static ISequenceIterator GetAtomizingIterator(ISequenceIterator @base, bool oneToOne)
    {
        if (SequenceTool.SupportsGetLength(@base))
        {
            var count = SequenceTool.GetLength(@base);
            if (count == 0)
            {
                return EmptyIterator.Instance;
            }
            if (count == 1)
            {
                var first = @base.Next() ?? throw new InvalidOperationException("Iterator reported one item but delivered none");
                return first.Atomize().Iterate();
            }
        }
        else if (@base is IAtomizedValueIterator atomizingIter)
        {
            return new AxisAtomizingIterator(atomizingIter);
        }
        return oneToOne ? new UntypedAtomizingIterator(@base) : new AtomizingIterator(@base);
    }

    /// <summary>The atomized value of a sequence.</summary>
    /// <param name="sequence">The sequence.</param>
    public static IAtomicSequence Atomize(ISequence sequence) =>
        sequence switch
        {
            IAtomicSequence atomic => atomic,
            EmptySequence => AtomicArray.EmptyAtomicArray,
            null => throw new ArgumentNullException(nameof(sequence)),
            _ => new AtomicArray(GetAtomizingIterator(sequence.Iterate(), false)),
        };

    /// <inheritdoc/>
    public override string ExpressionName => "data";

    /// <inheritdoc/>
    public override string ToString() => "data(" + BaseExpression + ")";

    /// <inheritdoc/>
    public override string ToShortString() => BaseExpression.ToShortString();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AtomizerElaborator();

    /// <summary>Evaluates an atomizer.</summary>
    public class AtomizerElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (Atomizer)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            var oneToOne = expr.IsUntyped && expr.BaseExpression.ItemType is INodeTest;
            return context =>
            {
                // The new error is thrown after the catch block, not in it (StackGuard)
                XPathException error;
                try
                {
                    var @base = baseEval(context);
                    return GetAtomizingIterator(@base, oneToOne);
                }
                catch (XPathException e) when (expr._roleSupplier is not null && !KeepsItsOwnMessage(e))
                {
                    error = e;
                }
                throw expr.AddRole(error, context);
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (Atomizer)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForItem();
            var nullable = Value.Cardinality.AllowsZero(expr.BaseExpression.Cardinality);
            if (nullable)
            {
                return context =>
                {
                    var it = baseEval(context);
                    return it?.Atomize().Head();
                };
            }
            return context => baseEval(context)!.Atomize().Head();
        }
    }

    /// <inheritdoc/>
    protected override void EmitExtraAttributes(ExpressionPresenter output)
    {
        if (_roleSupplier is not null)
        {
            output.EmitAttribute("diag", _roleSupplier().Save());
        }
    }
}
