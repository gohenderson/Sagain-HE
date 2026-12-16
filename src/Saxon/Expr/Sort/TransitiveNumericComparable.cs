// Ported from net/sf/saxon/expr/sort/TransitiveNumericComparable.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// A numeric value compared by XPath 4.0's transitive rules: exactly, as decimals, rather than
/// by converting to double.
/// </summary>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java; operators would suggest an ordering that NaN and mixed types don't have.")]
internal class TransitiveNumericComparable : IXPathComparable
{
    private readonly NumericValue _value;

    /// <summary>Wraps a numeric value.</summary>
    public TransitiveNumericComparable(NumericValue value)
    {
        _value = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Compares with another transitive numeric comparable.</summary>
    /// <exception cref="InvalidCastException">The other isn't one.</exception>
    public int CompareTo(IXPathComparable? other)
    {
        if (other is TransitiveNumericComparable t)
        {
            return _value.TransitiveCompareTo(t._value);
        }
        throw new InvalidCastException("Cannot compare numeric and non-numeric values");
    }
}
