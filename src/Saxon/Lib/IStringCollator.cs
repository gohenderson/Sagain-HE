// Ported from net/sf/saxon/lib/StringCollator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Str;

namespace Sagain.Lib;

/// <summary>
/// A collation: compares strings. (Java <c>StringCollator</c>.)
/// </summary>
/// <remarks>.NET Framework has no default interface methods, so Java's default
/// <c>isEqualToEmpty</c> is implemented by each class.</remarks>
internal interface IStringCollator
{
    /// <summary>The collation URI.</summary>
    string CollationUri { get; }

    /// <summary>Compares two strings: negative, zero or positive.</summary>
    int CompareStrings(UnicodeString o1, UnicodeString o2);

    /// <summary>Whether two strings are equal under this collation.</summary>
    bool ComparesEqual(UnicodeString s1, UnicodeString s2);

    /// <summary>Whether a string is equal to the empty string under this collation.</summary>
    bool IsEqualToEmpty(UnicodeString s1);

    /// <summary>A key for a string: two strings are equal under the collation if their keys are equal.</summary>
    IAtomicMatchKey GetCollationKey(UnicodeString s);
}
