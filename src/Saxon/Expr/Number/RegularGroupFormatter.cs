// Ported from net/sf/saxon/expr/number/RegularGroupFormatter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Str;

namespace Sagain.Expr.Number;

/// <summary>Grouping with the same separator every so many digits.</summary>
internal class RegularGroupFormatter : NumericGroupFormatter
{
    private readonly int _groupSize;
    private readonly string _groupSeparator;

    /// <summary>A formatter.</summary>
    /// <param name="grpSize">The number of digits in a group (0 for no grouping).</param>
    /// <param name="grpSep">The separator.</param>
    /// <param name="adjustedPicture">The picture without its separators.</param>
    public RegularGroupFormatter(int grpSize, string grpSep, UnicodeString adjustedPicture)
        : base(adjustedPicture)
    {
        _groupSize = grpSize;
        _groupSeparator = grpSep ?? throw new ArgumentNullException(nameof(grpSep));
    }

    /// <inheritdoc/>
    public override string Format(string value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (_groupSize > 0 && _groupSeparator.Length > 0)
        {
            var valueEx = StringView.Tidy(value);
            var temp = new StringBuilder(16);
            for (int i = valueEx.Length32 - 1, j = 0; i >= 0; i--, j++)
            {
                if (j != 0 && j % _groupSize == 0)
                {
                    temp.Insert(0, _groupSeparator);
                }
                StringTool.PrependWideChar(temp, valueEx.CodePointAt(i));
            }
            return temp.ToString();
        }
        return value;
    }

    /// <inheritdoc/>
    public override string? Separator => _groupSeparator;
}
