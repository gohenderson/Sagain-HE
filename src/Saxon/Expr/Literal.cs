// Ported from net/sf/saxon/expr/Literal.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A literal: an expression whose value is a constant, known at compile time.</summary>
/// <remarks>
/// Not ported: <c>process</c> (push evaluation goes through the elaborator), and exporting JNode
/// literals (XPath 4.0, Saxon-PE).
/// </remarks>
internal class Literal : Expression
{
    /// <summary>Creates a literal (use <see cref="MakeLiteral(IGroundedValue)"/> from outside).</summary>
    /// <param name="value">The value, which is reduced to its simplest form.</param>
    protected Literal(IGroundedValue value)
    {
        GroundedValue = (value ?? throw new ArgumentNullException(nameof(value))).Reduce();
    }

    /// <summary>The literal's value.</summary>
    public virtual IGroundedValue GroundedValue { get; }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override int NetCost => 0;

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            var value = GroundedValue;
            if (value is AtomicValue atomic)
            {
                return atomic.ItemType;
            }
            if (value.Length == 0)
            {
                return ErrorType.Instance;
            }
            return SaxonType.GetItemType(value, Configuration.TypeHierarchy);
        }
    }

    /// <summary>Whether the value is an instance of a sequence type.</summary>
    /// <param name="req">The sequence type.</param>
    /// <param name="th">The type hierarchy.</param>
    public virtual bool IsInstance(SequenceType req, TypeHierarchy th)
    {
        if (req is null)
        {
            throw new ArgumentNullException(nameof(req));
        }
        if (th is null)
        {
            throw new ArgumentNullException(nameof(th));
        }
        var value = GroundedValue;
        if (!Value.Cardinality.Allows(req.Cardinality, value.Length))
        {
            return false;
        }
        var requiredType = req.PrimaryType;
        if (ReferenceEquals(requiredType, AnyItemType.Instance))
        {
            return true;
        }
        if (value is IntegerRange)
        {
            return th.IsSubType(BuiltInAtomicType.Integer, requiredType);
        }
        if (value is IItem it)
        {
            return requiredType.Matches(it);
        }
        foreach (var item in value.Items())
        {
            if (!requiredType.Matches(item))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        var value = GroundedValue;
        if (value.Length == 0)
        {
            return UType.Void;
        }
        if (value is AtomicValue atomic)
        {
            return atomic.UType;
        }
        if (value is IFunctionItem)
        {
            return UType.Function;
        }
        return base.GetStaticUType(contextItemType);
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        var value = GroundedValue;
        if (value.Length == 0)
        {
            return StaticProperty.Empty;
        }
        if (value is IItem)
        {
            return StaticProperty.ExactlyOne;
        }
        var iter = value.Iterate();
        if (iter.Next() is null)
        {
            return StaticProperty.Empty;
        }
        return iter.Next() is not null ? StaticProperty.AllowsMany : StaticProperty.ExactlyOne;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        GroundedValue.Length == 0
            ? StaticProperty.SpecialPropertyMask & ~StaticProperty.HasSideEffects
            : StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    public override bool SupportsLazyEvaluation() => false;

    /// <inheritdoc/>
    public override bool IsVacuousExpression => GroundedValue.Length == 0;

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath) =>
        IsEmptySequence(this)
            ? new Pattern.ItemTypePattern(ErrorType.Instance)
            : base.ToPattern(config, firstInPath);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var l2 = new Literal(GroundedValue);
        ExpressionTool.CopyLocationInfo(this, l2);
        return l2;
    }

    /// <summary>None: a literal depends on nothing.</summary>
    public sealed override int ComputeDependencies() => 0;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => GroundedValue.Iterate();

    /// <summary>Iterates over the value (no context needed).</summary>
    public ISequenceIterator Iterate() => GroundedValue.Iterate();

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => GroundedValue.Head();

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | ProcessMethod | EvaluateMethod;

    /// <summary>
    /// Whether two literals hold the same value: the same items, where atomic values must be
    /// identical and of the same type, and nodes the same node.
    /// </summary>
    /// <param name="other">The other expression.</param>
    protected override bool EqualsExpression(Expression other)
    {
        if (other is not Literal lit)
        {
            return false;
        }
        var i0 = GroundedValue.Iterate();
        var i1 = lit.GroundedValue.Iterate();
        while (true)
        {
            var m0 = i0.Next();
            var m1 = i1.Next();
            if (m0 is null && m1 is null)
            {
                return true;
            }
            if (m0 is null || m1 is null)
            {
                return false;
            }
            if (ReferenceEquals(m0, m1))
            {
                continue;
            }
            var n0 = m0 is INodeInfo;
            var n1 = m1 is INodeInfo;
            if (n0 != n1)
            {
                return false;
            }
            if (n0)
            {
                if (m0.Equals(m1))
                {
                    continue;
                }
                return false;
            }
            var a0 = m0 as AtomicValue;
            var a1 = m1 as AtomicValue;
            if ((a0 is null) != (a1 is null))
            {
                return false;
            }
            if (a0 is not null && a1 is not null)
            {
                if (a0.IsIdentical(a1) && ReferenceEquals(a0.ItemType, a1.ItemType))
                {
                    continue;
                }
                return false;
            }
            return false;
        }
    }

    /// <inheritdoc/>
    protected override int ComputeHashCode() =>
        GroundedValue is IAtomicSequence atomics
            ? SimpleTypeComparison.Instance.Hash(atomics)
            : base.ComputeHashCode();

    /// <summary>The value, as the Java shows it.</summary>
    public override string ToString() => GroundedValue.ToString() ?? "";

    /// <inheritdoc/>
    public override string ExpressionName => "literal";

    /// <inheritdoc/>
    public override string ToShortString()
    {
        var value = GroundedValue;
        return value.Length switch
        {
            0 => "()",
            1 => value.ToShortString(),
            2 => "(" + value.Head()!.ToShortString() + ", " + value.ItemAt(1)!.ToShortString() + ")",
            _ => "(" + value.Head()!.ToShortString() + ", " + value.ItemAt(1)!.ToShortString() +
                 ", ...{" + value.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "})",
        };
    }

    /// <summary>Whether an expression is a literal holding one atomic value.</summary>
    /// <param name="exp">The expression.</param>
    public static bool IsAtomic(Expression exp) => exp is Literal { GroundedValue: AtomicValue };

    /// <summary>Whether an expression is a literal holding the empty sequence.</summary>
    /// <param name="exp">The expression.</param>
    public static bool IsEmptySequence(Expression exp) => exp is Literal lit && lit.GroundedValue.Length == 0;

    /// <summary>Whether an expression is a literal holding a given boolean.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="value">The boolean.</param>
    public static bool IsConstantBoolean(Expression exp, bool value) =>
        exp is Literal { GroundedValue: BooleanValue b } && b.BoolValue == value;

    /// <summary>Whether an expression is a literal with a given effective boolean value.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="value">The effective boolean value.</param>
    public static bool HasEffectiveBooleanValue(Expression exp, bool value)
    {
        if (exp is Literal lit)
        {
            try
            {
                return value == lit.GroundedValue.EffectiveBooleanValue();
            }
            catch (XPathException)
            {
                return false;
            }
        }
        return false;
    }

    /// <summary>Whether an expression is the integer literal 1.</summary>
    /// <param name="exp">The expression.</param>
    public static bool IsConstantOne(Expression exp) => exp is Literal { GroundedValue: Int64Value v } && v.ToLong() == 1;

    /// <summary>Whether an expression is the integer literal 0.</summary>
    /// <param name="exp">The expression.</param>
    public static bool IsConstantZero(Expression exp) => exp is Literal { GroundedValue: Int64Value v } && v.ToLong() == 0;

    /// <inheritdoc/>
    public override bool IsSubtreeExpression => true;

    /// <summary>A literal holding the empty sequence.</summary>
    public static Literal MakeEmptySequence() => new(EmptySequence.Instance);

    /// <summary>Makes a literal (a <see cref="StringLiteral"/> for a string).</summary>
    /// <param name="value">The value.</param>
    public static Literal MakeLiteral(IGroundedValue value)
    {
        value = (value ?? throw new ArgumentNullException(nameof(value))).Reduce();
        return value switch
        {
            StringValue sv => new StringLiteral(sv),
            IFunctionItem fn and not Ma.MapOrArray => new Functions.Hof.FunctionLiteral(fn),
            _ => new Literal(value),
        };
    }

    /// <summary>Makes a literal with the location of another expression.</summary>
    /// <param name="value">The value.</param>
    /// <param name="origin">The expression whose location to copy.</param>
    public static Literal MakeLiteral(IGroundedValue value, Expression origin)
    {
        var lit = MakeLiteral(value);
        ExpressionTool.CopyLocationInfo(origin, lit);
        return lit;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LiteralElaborator();

    /// <summary>Evaluates a literal: every form of evaluation returns the precomputed value.</summary>
    public class LiteralElaborator : PullElaborator
    {
        private IGroundedValue Value => ((Literal)Expression).GroundedValue;

        /// <inheritdoc/>
        public override ISequenceEvaluator Eagerly() => new LiteralEvaluator(Value);

        /// <inheritdoc/>
        public override ISequenceEvaluator Lazily(bool repeatable, bool lazyEvaluationRequired) => Eagerly();

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var value = Value;
            return _ => value.Iterate();
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var value = Value;
            var loc = Expression.Location;
            if (value is IItem it)
            {
                return (output, _) =>
                {
                    output.Append(it, loc, Event.ReceiverOption.AllNamespaces);
                    return null;
                };
            }
            return (output, _) =>
            {
                var iter = value.Iterate();
                for (var item = iter.Next(); item is not null; item = iter.Next())
                {
                    output.Append(item, loc, Event.ReceiverOption.AllNamespaces);
                }
                return null;
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var item = Value.Head();
            return _ => item;
        }

        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            try
            {
                var ebv = Value.EffectiveBooleanValue();
                return _ => ebv;
            }
            catch (XPathException e)
            {
                return _ => throw e;
            }
        }

        /// <inheritdoc/>
        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
        {
            try
            {
                var str = Value.UnicodeStringValue;
                return _ => str;
            }
            catch (XPathException e)
            {
                return _ => throw e;
            }
        }

        /// <inheritdoc/>
        public override StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
        {
            try
            {
                var str = Value.StringValue;
                return _ => str;
            }
            catch (XPathException e)
            {
                return _ => throw e;
            }
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => ExportValue(GroundedValue, output);

    /// <summary>Writes a value to an expression presenter, as exported expression trees show
    /// literals.</summary>
    /// <param name="value">The value.</param>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The value can't be exported.</exception>
    public static void ExportValue(ISequence value, ExpressionPresenter output)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        if (value.Head() is null)
        {
            output.StartElement("empty");
            output.EndElement();
        }
        else if (value is AtomicValue av)
        {
            ExportAtomicValue(av, output);
        }
        else if (value is IntegerRange range)
        {
            output.StartElement("range");
            output.EmitAttribute("from", range.Start);
            output.EmitAttribute("to", range.End);
            output.EndElement();
        }
        else if (value is INodeInfo node)
        {
            output.StartElement("node");
            var nodeKind = node.NodeKind;
            output.EmitAttribute("kind", nodeKind);
            if (output.Options.Explaining)
            {
                var name = node.DisplayName;
                if (name.Length != 0)
                {
                    output.EmitAttribute("name", name);
                }
            }
            else
            {
                switch (nodeKind)
                {
                    case SaxonType.Document:
                    case SaxonType.Element:
                        {
                            var sw = new UnicodeBuilder();
                            var props = new Serialize.SerializationProperties();
                            props.SetProperty("method", "xml");
                            props.SetProperty("indent", "no");
                            props.SetProperty("omit-xml-declaration", "yes");
                            Query.QueryResult.Serialize(node, sw, props);
                            output.EmitAttribute("content", sw.ToString());
                            output.EmitAttribute("baseUri", node.BaseUri);
                            break;
                        }
                    case SaxonType.Text:
                    case SaxonType.Comment:
                        output.EmitAttribute("content", node.StringValue);
                        break;
                    case SaxonType.Attribute:
                    case SaxonType.Namespace:
                    case SaxonType.ProcessingInstruction:
                        {
                            var name = NameOfNode.MakeName(node).StructuredQName;
                            if (name.LocalPart.Length != 0)
                            {
                                output.EmitAttribute("localName", name.LocalPart);
                            }
                            if (name.Prefix.Length != 0)
                            {
                                output.EmitAttribute("prefix", name.Prefix);
                            }
                            if (!name.HasUri(NamespaceUri.Null))
                            {
                                output.EmitAttribute("ns", name.NamespaceUri.ToString());
                            }
                            output.EmitAttribute("content", node.StringValue);
                            break;
                        }
                }
            }
            output.EndElement();
        }
        else if (value is Ma.Map.MapItem map)
        {
            output.StartElement("map");
            output.EmitAttribute("size", map.Size);
            foreach (var kvp in map.KeyValuePairs())
            {
                ExportAtomicValue(kvp.Key, output);
                ExportValue(kvp.Value, output);
            }
            output.EndElement();
        }
        else if (value is IFunctionItem fi)
        {
            fi.Export(output);
        }
        else if (value is IAnyExternalObject ext)
        {
            if (output.Options.Explaining)
            {
                output.StartElement("externalObject");
                output.EmitAttribute("class", ext.WrappedObject.GetType().FullName);
                output.EndElement();
            }
            else
            {
                throw new XPathException("Cannot export a stylesheet containing literal values bound to external Java objects",
                    SaxonErrorCode.SXST0070);
            }
        }
        else
        {
            output.StartElement("literal");
            if (value is IGroundedValue gv)
            {
                output.EmitAttribute("count", gv.Length);
            }
            SequenceTool.Supply(value.Iterate(), it => ExportValue(it, output));
            output.EndElement();
        }
    }

    /// <summary>Writes an atomic value to an expression presenter.</summary>
    /// <param name="value">The value.</param>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The value can't be exported.</exception>
    public static void ExportAtomicValue(AtomicValue value, ExpressionPresenter output)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        // The Java checks the value can be handled in SaxonJS when the target is "JS"; export for
        // SaxonJS needs Saxon-EE.
        var type = value.ItemType;
        var val = value.StringValue;
        if (type.Equals(BuiltInAtomicType.String))
        {
            output.StartElement("str");
            output.EmitAttribute("val", val);
            output.EndElement();
        }
        else if (type.Equals(BuiltInAtomicType.Integer))
        {
            output.StartElement("int");
            output.EmitAttribute("val", val);
            output.EndElement();
        }
        else if (type.Equals(BuiltInAtomicType.Decimal))
        {
            output.StartElement("dec");
            output.EmitAttribute("val", val);
            output.EndElement();
        }
        else if (type.Equals(BuiltInAtomicType.Double))
        {
            output.StartElement("dbl");
            output.EmitAttribute("val", val);
            output.EndElement();
        }
        else if (type.Equals(BuiltInAtomicType.Boolean))
        {
            output.StartElement(((BooleanValue)value).EffectiveBooleanValue() ? "true" : "false");
            output.EndElement();
        }
        else if (value is QualifiedNameValue qnv)
        {
            output.StartElement("qName");
            output.EmitAttribute("pre", qnv.Prefix);
            output.EmitAttribute("uri", qnv.NamespaceUri.ToString());
            output.EmitAttribute("loc", qnv.LocalName);
            if (!type.Equals(BuiltInAtomicType.QName))
            {
                output.EmitAttribute("type", type.EQName);
            }
            output.EndElement();
        }
        else
        {
            output.StartElement("atomic");
            output.EmitAttribute("val", val);
            output.EmitAttribute("type", AlphaCode.FromItemType(type));
            output.EndElement();
        }
    }
}
