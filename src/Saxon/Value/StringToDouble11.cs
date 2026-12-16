// Ported from net/sf/saxon/value/StringToDouble11.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Type;

namespace Sagain.Value;

/// <summary>Converts a string to an xs:double by the rules of XML Schema 1.1, where "+INF" is allowed.</summary>
internal sealed class StringToDouble11 : StringToDouble
{
    /// <summary>The instance.</summary>
    public static new StringToDouble11 Instance { get; } = new();

    private StringToDouble11()
    {
    }

    /// <summary>Positive infinity.</summary>
    protected override double SignedPositiveInfinity() => double.PositiveInfinity;
}
