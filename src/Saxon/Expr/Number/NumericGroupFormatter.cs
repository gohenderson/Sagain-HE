// Ported from net/sf/saxon/expr/number/NumericGroupFormatter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;

namespace Sagain.Expr.Number;

/// <summary>Puts grouping separators into the digits of a formatted number.</summary>
internal abstract class NumericGroupFormatter
{
    /// <summary>A formatter for a picture whose separators have been taken out.</summary>
    /// <param name="adjustedPicture">The picture without its separators.</param>
    protected NumericGroupFormatter(UnicodeString adjustedPicture) => AdjustedPicture = adjustedPicture;

    /// <summary>The picture without its grouping separators.</summary>
    public UnicodeString AdjustedPicture { get; }

    /// <summary>Puts the grouping separators into a string of digits.</summary>
    /// <param name="value">The digits.</param>
    public abstract string Format(string value);

    /// <summary>The grouping separator (the last one, if they vary), or null.</summary>
    public abstract string? Separator { get; }
}
