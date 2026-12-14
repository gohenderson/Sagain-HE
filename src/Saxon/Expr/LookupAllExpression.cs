// Ported from net/sf/saxon/expr/LookupAllExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Ma.Arrays;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;

namespace Saxon.Expr;

/// <summary>
/// A lookup of every entry, <c>E?*</c> (and the unary <c>?*</c>): the members of arrays and the
/// values of maps, in order.
/// </summary>
/// <remarks>
/// The Java makes an XPath 4.0 entry (a shaped map, with <c>LookupExpression.makeEntry</c>) for
/// each member or value through <c>ArrayEntriesIterator</c> and <c>MapEntriesIterator</c>, and
/// then takes its value; the port goes straight to the members and values, which gives the same
/// items in the same order. A literal result is made with <c>Literal.MakeLiteral</c>, which
/// makes a string a <c>StringLiteral</c> (the Java's <c>new Literal</c> doesn't); they evaluate
/// the same.
/// </remarks>
internal class LookupAllExpression : UnaryExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="lhs">The maps or arrays.</param>
    public LookupAllExpression(Expression lhs)
        : base(lhs)
    {
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.Inspect;

    /// <inheritdoc/>
    public override IItemType ItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => ItemType.UType;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var th = visitor.Configuration.TypeHierarchy;
        // Check the first operand
        Operand.TypeCheck(visitor, contextInfo);
        var containerType = BaseExpression.ItemType;
        var isArrayLookup = containerType is ArrayItemType;
        var isMapLookup = containerType is MapType or RecordType;
        // (The Java tests against ArrayItemType.INSTANCE, which is AnyFunctionType's function(*).)
        if (!isArrayLookup && !isMapLookup &&
            th.Relationship(containerType, MapType.AnyMapType) == Affinity.Disjoint &&
            th.Relationship(containerType, AnyFunctionType.Instance) == Affinity.Disjoint)
        {
            if (Value.Cardinality.AllowsZero(BaseExpression.Cardinality))
            {
                visitor.IssueWarning("The left-hand operand of '?' must be a map or an array; the expression can succeed only if the operand is an empty sequence "
                                     + containerType, "SXWN9026", Location);
            }
            else
            {
                throw new XPathException("The left-hand operand of '?' must be a map or an array; "
                                         + "the supplied expression is of type " + containerType, "XPTY0004")
                    .WithLocation(Location)
                    .AsTypeError()
                    .WithFailingExpression(this);
            }
        }
        if (BaseExpression is Literal)
        {
            return Literal.MakeLiteral(SequenceTool.ToGroundedValue(Iterate(visitor.StaticContext.MakeEarlyEvaluationContext())));
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.Optimize(visitor, contextInfo);
        if (BaseExpression is Literal)
        {
            return Literal.MakeLiteral(SequenceTool.ToGroundedValue(Iterate(visitor.StaticContext.MakeEarlyEvaluationContext())));
        }

        // See W3C bug 30228. In the interests of keeping certain tests streamable, we do a rewrite of [A,B,C]?*
        // to (A, B, C).
        if (BaseExpression is SquareArrayConstructor)
        {
            var children = new List<Expression>();
            foreach (var o in BaseExpression.Operands())
            {
                children.Add(o.ChildExpression.Copy(new RebindingMap()));
            }
            var block = new Block(children.ToArray());
            ExpressionTool.CopyLocationInfo(this, block);
            return block;
        }
        return this;
    }

    /// <inheritdoc/>
    public override double Cost => BaseExpression.Cost + 1;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new LookupAllExpression(BaseExpression.Copy(rebindings));

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is LookupAllExpression p && BaseExpression.IsEqual(p.BaseExpression);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => StringComparer.Ordinal.GetHashCode("LookupAll") ^ BaseExpression.GetHashCode();

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ToString() => ExpressionTool.Parenthesize(BaseExpression) + "?*";

    /// <inheritdoc/>
    public override string ToShortString() => BaseExpression.ToShortString() + "?*";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LookupAllElaborator();

    /// <summary>Elaborates a lookup of every entry.</summary>
    public class LookupAllElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (LookupAllExpression)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => new MappingIterator(baseEval(context), item => item switch
            {
                ArrayItem array => MembersIterator(array.Members()),
                MapItem map => MembersIterator(MapValues(map)),
                _ => throw new XPathException("Left-hand operand of lookup operator `?` must be a map or array", "XPTY0004").AsTypeError(),
            });
        }

        private static ValuesIterator MembersIterator(IEnumerable<IGroundedValue> values) => new(values.GetEnumerator());

        // The values of a map's entries, in order (the Java's MapEntriesIterator, then each entry's value).
        private static IEnumerable<IGroundedValue> MapValues(MapItem map)
        {
            foreach (var kvp in map.KeyValuePairs())
            {
                yield return kvp.Value;
            }
        }

        /// <summary>The items of a series of values, in order.</summary>
        private sealed class ValuesIterator(IEnumerator<IGroundedValue> values) : ISequenceIterator
        {
            private ISequenceIterator? _current;

            public IItem? Next()
            {
                while (true)
                {
                    var item = _current?.Next();
                    if (item is not null)
                    {
                        return item;
                    }
                    if (!values.MoveNext())
                    {
                        _current = null;
                        return null;
                    }
                    _current = values.Current.Iterate();
                }
            }

            public void Dispose() => values.Dispose();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("lookupAll", this);
        BaseExpression.Export(output);
        output.EndElement();
    }
}
