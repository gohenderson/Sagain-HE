// Ported from net/sf/saxon/expr/sort/NumericComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// A comparer for xsl:sort with data-type="number": each value is converted to a double (a
/// string that isn't a number becomes NaN), and NaN sorts first. <see cref="NumericComparer11"/>
/// converts strings by the rules of XSD 1.1.
/// </summary>
internal class NumericComparer : IAtomicComparer
{
    /// <summary>Creates the comparer, converting strings with the given converter.</summary>
    protected NumericComparer(StringToDouble converter)
    {
        Converter = converter;
    }

    /// <summary>The instance (Java <c>getInstance()</c>).</summary>
    public static NumericComparer Instance { get; } = new(StringToDouble.Instance);

    /// <summary>Converts strings to doubles.</summary>
    protected StringToDouble Converter { get; }

    /// <inheritdoc/>
    public IStringCollator? Collator => null;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context) => this;

    private double ToDouble(AtomicValue? a)
    {
        if (a is NumericValue n)
        {
            return n.ToDouble();
        }
        if (a is null)
        {
            return double.NaN;
        }
        try
        {
            return Converter.StringToNumber(a.UnicodeStringValue);
        }
        catch (FormatException)
        {
            return double.NaN;
        }
    }

    /// <inheritdoc/>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b)
    {
        var d1 = ToDouble(a);
        var d2 = ToDouble(b);
        if (double.IsNaN(d1))
        {
            return double.IsNaN(d2) ? 0 : -1;
        }
        if (double.IsNaN(d2))
        {
            return +1;
        }
        return d1 < d2 ? -1 : d1 > d2 ? +1 : 0;
    }

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => CompareAtomicValues(a, b) == 0;

    /// <inheritdoc/>
    public virtual string Save() => "NC";
}
