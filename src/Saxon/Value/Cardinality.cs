// Ported from net/sf/saxon/value/Cardinality.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;

namespace Sagain.Value;

/// <summary>
/// Operations on cardinalities: the <see cref="StaticProperty"/> bits that say whether a
/// sequence may be empty, may hold one item, and may hold more.
/// </summary>
internal static class Cardinality
{
    /// <summary>Whether a cardinality allows more than one item.</summary>
    /// <param name="cardinality">The cardinality.</param>
    public static bool AllowsMany(int cardinality) => (cardinality & StaticProperty.AllowsMany) != 0;

    /// <summary>
    /// Whether an expression is expected to return more than one item: as
    /// <see cref="AllowsMany"/>, but looking through variable references to let expressions,
    /// atomizers and filters.
    /// </summary>
    /// <param name="expression">The expression.</param>
    public static bool ExpectsMany(Expression expression)
    {
        if (expression is null)
        {
            throw new ArgumentNullException(nameof(expression));
        }
        if (expression is VariableReference vr && vr.Binding is LetExpression let)
        {
            return ExpectsMany(let.Sequence);
        }
        if (expression is Atomizer atomizer)
        {
            return ExpectsMany(atomizer.BaseExpression);
        }
        if (expression is FilterExpression filter)
        {
            return ExpectsMany(filter.SelectExpression);
        }
        return AllowsMany(expression.Cardinality);
    }

    /// <summary>Whether a cardinality allows an empty sequence.</summary>
    /// <param name="cardinality">The cardinality.</param>
    public static bool AllowsZero(int cardinality) => (cardinality & StaticProperty.AllowsZero) != 0;

    /// <summary>Whether a cardinality allows a sequence of a given length.</summary>
    /// <param name="cardinality">The cardinality.</param>
    /// <param name="count">The length.</param>
    public static bool Allows(int cardinality, int count) => count switch
    {
        0 => AllowsZero(cardinality),
        1 => (cardinality & StaticProperty.AllowsOne) != 0,
        _ => AllowsMany(cardinality),
    };

    /// <summary>The cardinality that allows what either of two allows.</summary>
    /// <param name="c1">The first cardinality.</param>
    /// <param name="c2">The second cardinality.</param>
    public static int Union(int c1, int c2)
    {
        var r = c1 | c2;
        // Zero or many, but not one, isn't a cardinality.
        if (r == (StaticProperty.AllowsMany | StaticProperty.AllowsZero))
        {
            r = StaticProperty.AllowsZeroOrMore;
        }
        return r;
    }

    /// <summary>The cardinality of the concatenation of two sequences.</summary>
    /// <param name="c1">The first sequence's cardinality.</param>
    /// <param name="c2">The second sequence's cardinality.</param>
    public static int Sum(int c1, int c2) => FromMinAndMax(Min(c1) + Min(c2), Max(c1) + Max(c2));

    internal static int Min(int cardinality)
    {
        if (AllowsZero(cardinality))
        {
            return 0;
        }
        return cardinality == StaticProperty.AllowsMany ? 2 : 1;
    }

    internal static int Max(int cardinality)
    {
        if (AllowsMany(cardinality))
        {
            return 2;
        }
        return cardinality == StaticProperty.AllowsZero ? 0 : 1;
    }

    /// <summary>The cardinality for a minimum and maximum length (2 meaning "more than one").</summary>
    /// <param name="min">The minimum length.</param>
    /// <param name="max">The maximum length.</param>
    public static int FromMinAndMax(int min, int max)
    {
        var zero = min == 0;
        var one = min <= 1 || max <= 1;
        var many = max > 1;
        return (zero ? StaticProperty.AllowsZero : 0) +
               (one ? StaticProperty.AllowsOne : 0) +
               (many ? StaticProperty.AllowsMany : 0);
    }

    /// <summary>Whether one cardinality allows everything another allows.</summary>
    /// <param name="c1">The wider cardinality.</param>
    /// <param name="c2">The narrower cardinality.</param>
    public static bool Subsumes(int c1, int c2) => (c1 | c2) == c1;

    /// <summary>The cardinality of a sequence of <paramref name="c1"/> items each mapped to <paramref name="c2"/> items.</summary>
    /// <param name="c1">The first cardinality.</param>
    /// <param name="c2">The second cardinality.</param>
    public static int Multiply(int c1, int c2)
    {
        if (c1 == StaticProperty.Empty || c2 == StaticProperty.Empty)
        {
            return StaticProperty.Empty;
        }
        if (c2 == StaticProperty.ExactlyOne)
        {
            return c1;
        }
        if (c1 == StaticProperty.ExactlyOne)
        {
            return c2;
        }
        if (c1 == StaticProperty.AllowsZeroOrOne && c2 == StaticProperty.AllowsZeroOrOne)
        {
            return StaticProperty.AllowsZeroOrOne;
        }
        if (c1 == StaticProperty.AllowsOneOrMore && c2 == StaticProperty.AllowsOneOrMore)
        {
            return StaticProperty.AllowsOneOrMore;
        }
        return StaticProperty.AllowsZeroOrMore;
    }

    /// <summary>A cardinality in words, for error messages: "zero or one" and so on.</summary>
    /// <param name="cardinality">The cardinality.</param>
    public static string Describe(int cardinality) => cardinality switch
    {
        StaticProperty.AllowsZeroOrOne => "zero or one",
        StaticProperty.ExactlyOne => "exactly one",
        StaticProperty.AllowsZeroOrMore => "zero or more",
        StaticProperty.AllowsOneOrMore => "one or more",
        StaticProperty.Empty => "exactly zero",
        StaticProperty.AllowsMany => "more than one",
        _ => "code " + cardinality.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>The occurrence indicator for a cardinality: "?", "", "*", "+" or "0".</summary>
    /// <param name="cardinality">The cardinality.</param>
    public static string GetOccurrenceIndicator(int cardinality) => cardinality switch
    {
        StaticProperty.AllowsZeroOrOne => "?",
        StaticProperty.ExactlyOne => "",
        StaticProperty.AllowsZeroOrMore => "*",
        StaticProperty.AllowsOneOrMore => "+",
        StaticProperty.AllowsMany => "+",
        StaticProperty.Empty => "0",
        _ => "*",
    };

    /// <summary>The cardinality for an occurrence indicator.</summary>
    /// <param name="indicator">"?", "*", "+", "1" or "" (exactly one); anything else means empty.</param>
    public static int FromOccurrenceIndicator(string indicator) => indicator switch
    {
        "?" => StaticProperty.AllowsZeroOrOne,
        "*" => StaticProperty.AllowsZeroOrMore,
        "+" => StaticProperty.AllowsOneOrMore,
        "1" => StaticProperty.AllowsOne,
        "" => StaticProperty.AllowsOne,
        _ => StaticProperty.AllowsZero,
    };

    /// <summary>The API's occurrence indicator for a cardinality.</summary>
    /// <param name="cardinality">The cardinality.</param>
    public static Sagain.Api.OccurrenceIndicator GetOccurrenceIndicatorForCardinality(int cardinality) => cardinality switch
    {
        StaticProperty.Empty => Sagain.Api.OccurrenceIndicator.Zero,
        StaticProperty.AllowsZeroOrOne => Sagain.Api.OccurrenceIndicator.ZeroOrOne,
        StaticProperty.AllowsZeroOrMore => Sagain.Api.OccurrenceIndicator.ZeroOrMore,
        StaticProperty.AllowsOne => Sagain.Api.OccurrenceIndicator.One,
        StaticProperty.AllowsOneOrMore => Sagain.Api.OccurrenceIndicator.OneOrMore,
        _ => Sagain.Api.OccurrenceIndicator.ZeroOrMore,
    };

    /// <summary>Whether an occurrence indicator allows a sequence of the given size.</summary>
    /// <param name="indicator">The indicator.</param>
    /// <param name="size">The sequence's size.</param>
    public static bool OccurrenceIndicatorAllows(Sagain.Api.OccurrenceIndicator indicator, int size) => indicator switch
    {
        Sagain.Api.OccurrenceIndicator.Zero => size == 0,
        Sagain.Api.OccurrenceIndicator.ZeroOrOne => size <= 1,
        Sagain.Api.OccurrenceIndicator.ZeroOrMore => true,
        Sagain.Api.OccurrenceIndicator.One => size == 1,
        Sagain.Api.OccurrenceIndicator.OneOrMore => size > 0,
        _ => false,
    };

    /// <summary>The cardinality for an API occurrence indicator.</summary>
    /// <param name="indicator">The indicator.</param>
    public static int StaticPropertyFromOccurrenceIndicator(Sagain.Api.OccurrenceIndicator indicator) => indicator switch
    {
        Sagain.Api.OccurrenceIndicator.Zero => StaticProperty.Empty,
        Sagain.Api.OccurrenceIndicator.ZeroOrOne => StaticProperty.AllowsZeroOrOne,
        Sagain.Api.OccurrenceIndicator.ZeroOrMore => StaticProperty.AllowsZeroOrMore,
        Sagain.Api.OccurrenceIndicator.One => StaticProperty.AllowsOne,
        Sagain.Api.OccurrenceIndicator.OneOrMore => StaticProperty.AllowsOneOrMore,
        _ => StaticProperty.Empty,
    };
}
