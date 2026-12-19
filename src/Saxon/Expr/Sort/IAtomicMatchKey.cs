// Ported from net/sf/saxon/expr/sort/AtomicMatchKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// A key for matching atomic values (in grouping, distinct-values, maps and the like):
/// two values match if their keys are equal (<see cref="object.Equals(object)"/> and
/// <see cref="object.GetHashCode"/>). (Java <c>AtomicMatchKey</c>.)
/// </summary>
/// <remarks>.NET Framework has no default interface methods: Java's default
/// <c>longHashCode()</c> is <see cref="AtomicMatchKeys.LongHashCode"/>.</remarks>
internal interface IAtomicMatchKey
{
    /// <summary>An atomic value the key was made from (or one equal to it).</summary>
    AtomicValue AsAtomic();
}

/// <summary>Helpers for <see cref="IAtomicMatchKey"/>. New in the port, for Java's default method.</summary>
internal static class AtomicMatchKeys
{
    /// <summary>
    /// A 64-bit hash code: a Unicode string's own <see cref="Str.UnicodeString.LongHashCode"/>
    /// (which overrides the Java's default), otherwise the 32-bit hash code in both halves (Java's
    /// default <c>longHashCode()</c>).
    /// </summary>
    public static long LongHashCode(IAtomicMatchKey key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        if (key is Str.UnicodeString us)
        {
            return us.LongHashCode();
        }
        long hash = key.GetHashCode();
        return (hash << 32) | hash;
    }
}
