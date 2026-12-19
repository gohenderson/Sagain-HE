// Ported from net/sf/saxon/expr/compat/TypeChecker10.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Compat;

/// <summary>
/// The type checker of XPath 1.0 compatibility mode (an XSLT stylesheet with
/// <c>version="1.0"</c>): a sequence where one item is wanted gives its first item, and a
/// string or number wanted is made with <c>string()</c> or <c>number()</c>; general
/// comparisons and arithmetic follow XPath 1.0's rules.
/// </summary>
internal class TypeChecker10 : TypeChecker
{
    /// <inheritdoc/>
    public override Expression StaticTypeCheck(Expression supplied, SequenceType req, Func<RoleDiagnostic> roleSupplier,
                                               ExpressionVisitor visitor)
    {
        if (supplied is null)
        {
            throw new ArgumentNullException(nameof(supplied));
        }
        if (req is null)
        {
            throw new ArgumentNullException(nameof(req));
        }
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (supplied.ImplementsStaticTypeCheck)
        {
            return supplied.StaticTypeCheck(req, true, roleSupplier, visitor);
        }
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        if (!Cardinality.AllowsMany(req.Cardinality) && Cardinality.AllowsMany(supplied.Cardinality))
        {
            var cexp = FirstItemExpression.MakeFirstItemExpression(supplied);
            cexp.AdoptChildExpression(supplied);
            supplied = cexp;
        }
        var reqItemType = req.PrimaryType;
        if (req.PrimaryType.Equals(BuiltInAtomicType.String) &&
            !Cardinality.AllowsMany(req.Cardinality) &&
            !th.IsSubType(supplied.ItemType, BuiltInAtomicType.String))
        {
            return MakeCall("string", supplied, config, visitor);
        }
        // As the Java has it: "numeric, or (double, singleton and not already a double)".
        if (reqItemType.Equals(NumericType.Instance) ||
            (reqItemType.Equals(BuiltInAtomicType.Double) &&
             !Cardinality.AllowsMany(req.Cardinality) &&
             !th.IsSubType(supplied.ItemType, BuiltInAtomicType.Double)))
        {
            return MakeCall("number", supplied, config, visitor);
        }
        return base.StaticTypeCheck(supplied, req, roleSupplier, visitor);
    }

    private static Expression MakeCall(string name, Expression supplied, Configuration config, ExpressionVisitor visitor)
    {
        var rsc = new RetainedStaticContext(config);
        var fn = SystemFunction.MakeCall(name, rsc, supplied);
        try
        {
            return fn.TypeCheck(visitor, config.DefaultContextItemStaticInfo);
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(supplied.Location).AsStaticError()))
        {
            throw;
        }
    }

    /// <inheritdoc/>
    public override Expression MakeArithmeticExpression(Expression lhs, OperatorSymbol op, Expression rhs) =>
        new ArithmeticExpression10(lhs, op, rhs);

    /// <inheritdoc/>
    public override Expression MakeGeneralComparison(Expression lhs, OperatorSymbol op, Expression rhs) =>
        new GeneralComparison10(lhs, op, rhs);

    /// <inheritdoc/>
    public override Expression ProcessValueOf(Expression selectExpression, Configuration config)
    {
        if (selectExpression is null)
        {
            throw new ArgumentNullException(nameof(selectExpression));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var th = config.TypeHierarchy;
        var select = selectExpression;
        if (!select.ItemType.IsPlainType)
        {
            select = Atomizer.MakeAtomizer(select, null);
        }
        if (Cardinality.AllowsMany(select.Cardinality))
        {
            select = FirstItemExpression.MakeFirstItemExpression(select);
        }
        if (!th.IsSubType(select.ItemType, BuiltInAtomicType.String))
        {
            var converter = new AtomicSequenceConverter(select, BuiltInAtomicType.String);
            converter.AllocateConverterStatically(config, false);
            select = converter;
        }
        return select;
    }
}
