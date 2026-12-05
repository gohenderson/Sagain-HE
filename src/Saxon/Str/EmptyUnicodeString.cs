// Ported from net/sf/saxon/str/EmptyUnicodeString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>The zero-length string.</summary>
public sealed class EmptyUnicodeString : UnicodeString
{
    private EmptyUnicodeString()
    {
    }

    /// <summary>The single instance (Java: <c>getInstance()</c>).</summary>
    public static EmptyUnicodeString Instance { get; } = new();

    /// <inheritdoc/>
    public override long Length => 0;

    /// <inheritdoc/>
    public override int Length32 => 0;

    /// <inheritdoc/>
    public override bool IsEmpty => true;

    /// <inheritdoc/>
    public override int Width => 0;

    /// <summary>Returns <paramref name="other"/>.</summary>
    public override UnicodeString Concat(UnicodeString other) => other;

    internal override void Copy8Bit(byte[] target, int offset)
    {
        // nothing to copy
    }

    internal override void Copy16Bit(char[] target, int offset)
    {
        // nothing to copy
    }

    internal override void Copy24Bit(byte[] target, int offset)
    {
        // nothing to copy
    }

    internal override void Copy32Bit(int[] target, int offset)
    {
        // nothing to copy
    }

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        CheckSubstringBounds(start, end);
        return this;
    }

    /// <summary>Always throws: the empty string has no code points.</summary>
    public override int CodePointAt(long index) => throw new ArgumentOutOfRangeException(nameof(index));

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from) => -1;

    /// <summary>Zero if <paramref name="other"/> is empty and <paramref name="from"/> is zero; otherwise -1.</summary>
    public override long IndexOf(UnicodeString other, long from)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return other.IsEmpty && from == 0 ? 0 : -1;
    }

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from) => -1;

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints() => [];

    /// <inheritdoc/>
    public override int GetHashCode() => 0;

    /// <inheritdoc/>
    protected override bool EqualsCore(UnicodeString other) => other.IsEmpty;

    /// <inheritdoc/>
    protected override int CompareToCore(UnicodeString other) => other.IsEmpty ? 0 : -1;

    /// <summary>The empty string.</summary>
    public override string ToString() => "";
}
