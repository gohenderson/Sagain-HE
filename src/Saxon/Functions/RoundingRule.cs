// Ported from net/sf/saxon/functions/Round.java (Saxon-HE 13.1): the enum Round.RoundingRule.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Functions;

/// <summary>
/// How <c>fn:round</c> rounds (its <c>$mode</c> argument in XPath 4.0). Java
/// <c>Round.RoundingRule</c>, a nested enum, here a top-level one so the function class can
/// come later.
/// </summary>
public enum RoundingRule
{
    /// <summary>Toward negative infinity.</summary>
    Floor,

    /// <summary>Toward positive infinity.</summary>
    Ceiling,

    /// <summary>Toward zero.</summary>
    TowardZero,

    /// <summary>Away from zero.</summary>
    AwayFromZero,

    /// <summary>To the nearest; halfway toward negative infinity.</summary>
    HalfToFloor,

    /// <summary>To the nearest; halfway toward positive infinity (XPath's default).</summary>
    HalfToCeiling,

    /// <summary>To the nearest; halfway toward zero.</summary>
    HalfTowardZero,

    /// <summary>To the nearest; halfway away from zero.</summary>
    HalfAwayFromZero,

    /// <summary>To the nearest; halfway to the even neighbour.</summary>
    HalfToEven,
}
