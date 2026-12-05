// Ported from net/sf/saxon/str/WhitespaceString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>A string of whitespace only, held compactly.</summary>
public abstract class WhitespaceString : UnicodeString
{
    /// <summary>The same string in an ordinary form.</summary>
    public abstract UnicodeString Uncompress();

    /// <inheritdoc/>
    public override int Width => 7;

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end) => Uncompress().Substring(start, end);

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from) => Uncompress().IndexOf(codePoint, from); // faster is possible, but not needed

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from) => Uncompress().IndexWhere(predicate, from);

    /// <inheritdoc/>
    public override string ToString() => Uncompress().ToString();

    /// <summary>Writes the string to <paramref name="writer"/>.</summary>
    /// <exception cref="IOException">Writing fails.</exception>
    public abstract void Write(IUnicodeWriter writer);

    internal override void Copy8Bit(byte[] target, int offset) => Uncompress().Copy8Bit(target, offset);

    internal override void Copy16Bit(char[] target, int offset) => Uncompress().Copy16Bit(target, offset);

    internal override void Copy24Bit(byte[] target, int offset) => Uncompress().Copy24Bit(target, offset);

    internal override void Copy32Bit(int[] target, int offset) => Uncompress().Copy32Bit(target, offset);

    /// <summary>
    /// Writes the string to <paramref name="writer"/>, escaping each character whose entry in
    /// <paramref name="specialChars"/> is true as a character reference.
    /// </summary>
    /// <exception cref="IOException">Writing fails.</exception>
    public abstract void WriteEscape(IReadOnlyList<bool> specialChars, IUnicodeWriter writer);
}
