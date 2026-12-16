// Ported from net/sf/saxon/expr/number/IrregularGroupFormatter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Str;
using Sagain.Z;

namespace Sagain.Expr.Number;

/// <summary>Grouping with separators at given positions, counted from the right.</summary>
internal class IrregularGroupFormatter : NumericGroupFormatter
{
    private readonly IntSet _groupingPositions;
    private readonly IList<int> _separators;

    /// <summary>A formatter.</summary>
    /// <param name="groupingPositions">The positions of the separators, in digits from the right.</param>
    /// <param name="sep">The separators, from the right.</param>
    /// <param name="adjustedPicture">The picture without its separators.</param>
    public IrregularGroupFormatter(IntSet groupingPositions, IList<int> sep, UnicodeString adjustedPicture)
        : base(adjustedPicture)
    {
        _groupingPositions = groupingPositions ?? throw new ArgumentNullException(nameof(groupingPositions));
        _separators = sep ?? throw new ArgumentNullException(nameof(sep));
    }

    /// <inheritdoc/>
    public override string Format(string value)
    {
        var @in = StringView.Tidy(value ?? throw new ArgumentNullException(nameof(value)));
        var length = @in.Length32;
        var m = 0;
        for (var l = 0; l < length; l++)
        {
            if (_groupingPositions.Contains(l))
            {
                m++;
            }
        }
        var @out = new int[length + m];
        var j = 0;
        var k = @out.Length - 1;
        for (var i = length - 1; i >= 0; i--)
        {
            @out[k--] = @in.CodePointAt(i);
            if (i > 0 && _groupingPositions.Contains(length - i))
            {
                @out[k--] = _separators[j++];
            }
        }
        return StringTool.FromCodePoints(@out, @out.Length).ToString();
    }

    /// <inheritdoc/>
    public override string? Separator
    {
        get
        {
            if (_separators.Count == 0)
            {
                return null;
            }
            var sb = new StringBuilder(2);
            sb.Append(char.ConvertFromUtf32(_separators[_separators.Count - 1]));
            return sb.ToString();
        }
    }
}
