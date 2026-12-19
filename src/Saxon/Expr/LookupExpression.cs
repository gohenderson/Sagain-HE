// Ported from net/sf/saxon/expr/LookupExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A lookup expression, <c>E?K</c> (and the unary <c>?K</c>, whose left operand is the context
/// item): the members of arrays, or the values of maps, for the keys that the right operand gives.
/// </summary>
/// <remarks>
/// Not ported: lookups on external objects (Saxon-PE), record types (XPath 4.0) and <c>makeEntry</c>
/// (XPath 4.0's entries). As in Saxonica's .NET build (its
/// <c>CSharpReplaceBody</c> hint), the left operand must be maps or arrays, without the Java's
/// external objects.
/// </remarks>
internal class LookupExpression : BinaryExpression
{
    private bool _isClassified;

    /// <summary>Whether the left operand is known to be arrays.</summary>
    protected bool IsArrayLookup { get; set; }

    /// <summary>Whether the left operand is known to be maps.</summary>
    protected bool IsMapLookup { get; set; }

    /// <summary>Whether the left operand is known to be one item.</summary>
    protected bool IsSingleContainer { get; set; }

    /// <summary>Whether the right operand is known to be one key.</summary>
    protected bool IsSingleEntry { get; set; }

    /// <summary>Creates the expression.</summary>
    /// <param name="start">The maps or arrays.</param>
    /// <param name="step">The keys.</param>
    public LookupExpression(Expression start, Expression step)
        : base(start, OperatorSymbol.Lookup, step)
    {
    }

    /// <inheritdoc/>
    protected override OperandRole GetOperandRole(int arg) => arg == 0 ? OperandRole.Inspect : OperandRole.Absorb;

    /// <inheritdoc/>
    public override string ExpressionName => "lookupExp";

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            if (_isClassified)
            {
                if (IsArrayLookup && LhsExpression.ItemType is ArrayItemType arrayType)
                {
                    return arrayType.MemberType.PrimaryType;
                }
                if (IsMapLookup && LhsExpression.ItemType is MapType mapType)
                {
                    return mapType.ValueType.PrimaryType;
                }
            }
            return AnyItemType.Instance;
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => ItemType.UType;

    /// <summary>The item type the left operand must have: <c>map(*) | array(*)</c>.</summary>
    public static IItemType RequiredItemTypeOfLhs => ChoiceItemType.Of(MapType.AnyMapType, ArrayItemType.AnyArrayType);

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        if (Literal.IsEmptySequence(LhsExpression))
        {
            return LhsExpression;
        }
        // Check the first operand
        Lhs.TypeCheck(visitor, contextInfo);
        var containerType = LhsExpression.ItemType;
        if (ReferenceEquals(containerType, ErrorType.Instance))
        {
            return LhsExpression;
        }
        IsArrayLookup = containerType is ArrayItemType;
        IsMapLookup = containerType is MapType;
        IsSingleContainer = LhsExpression.Cardinality == StaticProperty.ExactlyOne;
        if (!IsArrayLookup && !IsMapLookup)
        {
            RoleDiagnostic Role0() => new(RoleDiagnostic.BinaryExpr, "?", 0);
            LhsExpression = SequenceCoercer.MakeSequenceCoercer(
                LhsExpression,
                SequenceType.MakeSequenceType(RequiredItemTypeOfLhs, StaticProperty.AllowsZeroOrMore),
                Role0,
                true);
        }
        // Now check the second operand
        Rhs.TypeCheck(visitor, contextInfo);
        RoleDiagnostic Role1() => new(RoleDiagnostic.BinaryExpr, "?", 1);
        var tc = config.GetTypeChecker(false);
        var req = IsArrayLookup ? BuiltInAtomicType.Integer.ZeroOrMore() : BuiltInAtomicType.AnyAtomic.ZeroOrMore();
        RhsExpression = tc.StaticTypeCheck(RhsExpression, req, Role1, visitor);
        IsSingleEntry = RhsExpression.Cardinality == StaticProperty.ExactlyOne;
        _isClassified = true;
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Lhs.Optimize(visitor, contextInfo);
        Rhs.Optimize(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override double Cost => LhsExpression.Cost * RhsExpression.Cost;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new LookupExpression(LhsExpression.Copy(rebindings), RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        exp.IsArrayLookup = IsArrayLookup;
        exp.IsMapLookup = IsMapLookup;
        exp.IsSingleEntry = IsSingleEntry;
        exp.IsSingleContainer = IsSingleContainer;
        return exp;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        if (IsSingleContainer && IsSingleEntry)
        {
            if (IsArrayLookup)
            {
                if (LhsExpression.ItemType is ArrayItemType arrayType)
                {
                    var memberCard = arrayType.MemberType.Cardinality;
                    return RetainedStaticContext!.PackageData.HostLanguageVersion >= 40
                        ? Value.Cardinality.Union(memberCard, StaticProperty.AllowsZero)
                        : memberCard;
                }
            }
            else if (IsMapLookup && LhsExpression.ItemType is MapType mapType)
            {
                return Value.Cardinality.Union(mapType.ValueType.Cardinality, StaticProperty.AllowsZero);
            }
        }
        return StaticProperty.AllowsZeroOrMore;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is LookupExpression p && LhsExpression.IsEqual(p.LhsExpression) && RhsExpression.IsEqual(p.RhsExpression);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => LhsExpression.GetHashCode() ^ RhsExpression.GetHashCode();

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <summary>An iterator over a value, or an empty one for null.</summary>
    /// <param name="value">The value, or null.</param>
    protected static ISequenceIterator OptionalGroundedValueIterator(IGroundedValue? value) =>
        value is null ? EmptyIterator.Instance : value.Iterate();

    /// <summary>Throws XPTY0004: an item on the left of <c>?</c> is neither a map nor an array.</summary>
    /// <param name="exp">The lookup expression.</param>
    /// <param name="baseItem">The item.</param>
    protected static XPathException MustBeArrayOrMap(Expression exp, IItem baseItem) =>
        new XPathException("The items on the LHS of the '?' operator must be maps or arrays; but value (" +
                           baseItem!.ToShortString() + ") was supplied", "XPTY0004")
            .AsTypeError()
            .WithLocation(exp?.Location)
            .WithFailingExpression(exp);

    /// <inheritdoc/>
    public override string ToString()
    {
        string rhs;
        if (RhsExpression is Literal lit)
        {
            if (lit is StringLiteral sl && NameChecker.IsValidNCName(sl.Stringify()))
            {
                rhs = sl.Stringify();
            }
            else if (lit.GroundedValue is Int64Value)
            {
                rhs = lit.GroundedValue.ToString()!;
            }
            else
            {
                rhs = ExpressionTool.Parenthesize(lit);
            }
        }
        else
        {
            rhs = ExpressionTool.Parenthesize(RhsExpression);
        }
        return ExpressionTool.Parenthesize(LhsExpression) + "?" + rhs;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LookupElaborator();

    /// <summary>Elaborates a lookup expression.</summary>
    public class LookupElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (LookupExpression)Expression;
            if (expr.IsArrayLookup)
            {
                if (expr.IsSingleContainer && expr.IsSingleEntry)
                {
                    var lhs = expr.LhsExpression.MakeElaborator().ElaborateForItem();
                    var rhs = expr.RhsExpression.MakeElaborator().ElaborateForItem();
                    return context =>
                    {
                        var array = (ArrayItem)lhs(context)!;
                        var subscript = (IntegerValue)rhs(context)!;
                        var index = ArrayFunctionSet.CheckSubscript(subscript, array.ArrayLength);
                        return array.Get(index - 1).Iterate();
                    };
                }
                if (expr.IsSingleEntry)
                {
                    var lhs = expr.LhsExpression.MakeElaborator().ElaborateForPull();
                    var rhs = expr.RhsExpression.MakeElaborator().ElaborateForItem();
                    return context =>
                    {
                        var subscriptValue = (IntegerValue)rhs(context)!;
                        return MappingIterator.Map(lhs(context), baseItem =>
                        {
                            var array = (ArrayItem)baseItem;
                            var index = ArrayFunctionSet.CheckSubscript(subscriptValue, array.ArrayLength);
                            return array.Get(index - 1).Iterate();
                        });
                    };
                }
                {
                    var lhs = expr.LhsExpression.MakeElaborator().ElaborateForPull();
                    var rhs = expr.RhsExpression.MakeElaborator().ElaborateForPull();
                    return context =>
                    {
                        var baseIterator = lhs(context);
                        var rhsValue = SequenceTool.ToGroundedValue(rhs(context));
                        return MappingIterator.Map(baseIterator, baseItem =>
                            MappingIterator.Map(rhsValue.Iterate(), index =>
                            {
                                var array = (ArrayItem)baseItem;
                                var ix = ArrayFunctionSet.CheckSubscript((IntegerValue)index, array.ArrayLength);
                                return array.Get(ix - 1).Iterate();
                            }));
                    };
                }
            }
            if (expr.IsMapLookup)
            {
                if (expr.IsSingleContainer && expr.IsSingleEntry)
                {
                    var lhs = expr.LhsExpression.MakeElaborator().ElaborateForItem();
                    var rhs = expr.RhsExpression.MakeElaborator().ElaborateForItem();
                    return context =>
                    {
                        var map = (MapItem)lhs(context)!;
                        var key = (AtomicValue)rhs(context)!;
                        return OptionalGroundedValueIterator(map.Get(key));
                    };
                }
                if (expr.IsSingleEntry)
                {
                    var lhs = expr.LhsExpression.MakeElaborator().ElaborateForPull();
                    var rhs = expr.RhsExpression.MakeElaborator().ElaborateForItem();
                    return context =>
                    {
                        var baseIterator = lhs(context);
                        var key = (AtomicValue)rhs(context)!;
                        return MappingIterator.Map(baseIterator, baseItem => OptionalGroundedValueIterator(((MapItem)baseItem).Get(key)));
                    };
                }
                {
                    var lhs = expr.LhsExpression.MakeElaborator().ElaborateForPull();
                    var rhs = expr.RhsExpression.MakeElaborator().ElaborateForPull();
                    return context =>
                    {
                        var baseIterator = lhs(context);
                        var rhsVal = SequenceTool.ToGroundedValue(rhs(context));
                        return MappingIterator.Map(baseIterator, baseItem =>
                            MappingIterator.Map(rhsVal.Iterate(), index =>
                                OptionalGroundedValueIterator(((MapItem)baseItem).Get((AtomicValue)index))));
                    };
                }
            }
            {
                // modifier = content, type of LHS statically unknown
                var lhs = expr.LhsExpression.MakeElaborator().ElaborateForPull();
                var rhs = expr.RhsExpression.MakeElaborator().ElaborateForPull();
                return context =>
                {
                    var baseIterator = lhs(context);
                    var rhsVal = SequenceTool.ToGroundedValue(rhs(context));
                    return new MappingIterator(baseIterator, baseItem =>
                    {
                        switch (baseItem.Genre)
                        {
                            case Genre.Array:
                                {
                                    var array = (ArrayItem)baseItem;
                                    return new MappingIterator(rhsVal.Iterate(), index =>
                                    {
                                        if (index is IntegerValue iv)
                                        {
                                            var subscript = ArrayFunctionSet.CheckSubscript(iv, array.ArrayLength) - 1;
                                            return array.Get(subscript).Iterate();
                                        }
                                        return EmptyIterator.Instance;
                                    });
                                }
                            case Genre.Map:
                                {
                                    var map = (MapItem)baseItem;
                                    return MappingIterator.Map(rhsVal.Iterate(), key => OptionalGroundedValueIterator(map.Get((AtomicValue)key)));
                                }
                            default:
                                throw MustBeArrayOrMap(expr, baseItem);
                        }
                    });
                };
            }
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("lookup", this);
        LhsExpression.Export(output);
        RhsExpression.Export(output);
        output.EndElement();
    }
}
