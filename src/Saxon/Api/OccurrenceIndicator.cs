// Ported from net/sf/saxon/s9api/OccurrenceIndicator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Api;

/// <summary>An occurrence indicator: how many items a sequence type allows.</summary>
public enum OccurrenceIndicator
{
    /// <summary>No items (the empty sequence).</summary>
    Zero,

    /// <summary>Zero or one item (<c>?</c>).</summary>
    ZeroOrOne,

    /// <summary>Any number of items (<c>*</c>).</summary>
    ZeroOrMore,

    /// <summary>Exactly one item.</summary>
    One,

    /// <summary>One or more items (<c>+</c>).</summary>
    OneOrMore,
}

/// <summary>The operations of the Java's <c>OccurrenceIndicator</c> enum.</summary>
public static class OccurrenceIndicatorExtensions
{
    /// <summary>The occurrence indicator for a cardinality (<see cref="Sagain.Expr.StaticProperty"/> bits).</summary>
    /// <param name="cardinality">The cardinality.</param>
    public static OccurrenceIndicator GetOccurrenceIndicator(int cardinality) =>
        Cardinality.GetOccurrenceIndicatorForCardinality(cardinality);

    /// <summary>Whether every sequence size one indicator allows, another allows too.</summary>
    /// <param name="indicator">This indicator.</param>
    /// <param name="other">The other indicator.</param>
    public static bool Subsumes(this OccurrenceIndicator indicator, OccurrenceIndicator other) =>
        Cardinality.Subsumes(Cardinality.StaticPropertyFromOccurrenceIndicator(indicator),
            Cardinality.StaticPropertyFromOccurrenceIndicator(other));

    /// <summary>The indicator as written in a sequence type: "0", "?", "*", "" or "+".</summary>
    /// <param name="indicator">The indicator.</param>
    public static string ToDisplayString(this OccurrenceIndicator indicator) => indicator switch
    {
        OccurrenceIndicator.Zero => "0",
        OccurrenceIndicator.ZeroOrOne => "?",
        OccurrenceIndicator.ZeroOrMore => "*",
        OccurrenceIndicator.One => "",
        OccurrenceIndicator.OneOrMore => "+",
        _ => "!!!",
    };
}
