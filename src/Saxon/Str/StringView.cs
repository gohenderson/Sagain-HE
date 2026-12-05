// Ported from net/sf/saxon/str/StringView.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>
/// A <see cref="UnicodeString"/> over an ordinary .NET string. It turns the string into code
/// points (see <see cref="Tidy()"/>) only when something needs them.
/// </summary>
public class StringView : UnicodeString
{
    private readonly string _baseString;
    private UnicodeString? _baseUnicodeString; // made on demand

    private StringView(string baseString)
    {
        if (baseString is null)
        {
            throw new ArgumentNullException(nameof(baseString));
        }
        _baseString = baseString;
    }

    /// <summary>A view of <paramref name="baseString"/>, converted only when needed.</summary>
    public static UnicodeString Of(string baseString) => new StringView(baseString);

    /// <summary>A view of <paramref name="baseString"/>, converted to code points now.</summary>
    public static UnicodeString Wrap(string baseString) => new StringView(baseString).Tidy();

    /// <summary>The code points of <paramref name="baseString"/> (the same as <see cref="Wrap"/>).</summary>
    public static UnicodeString Tidy(string baseString) => new StringView(baseString).Tidy();

    /// <summary>
    /// The string as code points, made the first time it's asked for. (The Java method is
    /// <c>synchronized</c>; here two threads may both convert, and one result is kept: they're equal.)
    /// </summary>
    public override UnicodeString Tidy()
    {
        var tidied = Volatile.Read(ref _baseUnicodeString);
        if (tidied is not null)
        {
            return tidied;
        }
        tidied = StringTool.FromCharSequence(_baseString);
        return Interlocked.CompareExchange(ref _baseUnicodeString, tidied, null) ?? tidied;
    }

    /// <inheritdoc/>
    public override bool IsEmpty => _baseString.Length == 0;

    /// <summary>The length in code points if it's known yet, otherwise in UTF-16 code units.</summary>
    public override long EstimatedLength => _baseUnicodeString?.Length ?? _baseString.Length;

    /// <inheritdoc/>
    public override long Length => Tidy().Length;

    /// <inheritdoc/>
    public override int Width => Tidy().Width;

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from) => Tidy().IndexOf(codePoint, from);

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from) => Tidy().IndexWhere(predicate, from);

    /// <inheritdoc/>
    public override int CodePointAt(long index) => Tidy().CodePointAt(index);

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end) => Tidy().Substring(start, end);

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints() =>
        _baseUnicodeString?.CodePoints() ?? StringTool.CodePoints(_baseString);

    /// <summary>
    /// This string followed by <paramref name="other"/>. Two views make a view of the joined
    /// .NET strings.
    /// </summary>
    public override UnicodeString Concat(UnicodeString other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (other is StringView otherView)
        {
            var sv = new StringView(_baseString + otherView._baseString);
            var us1 = _baseUnicodeString;
            var us2 = otherView._baseUnicodeString;
            if (us1 is not null && us2 is not null)
            {
                // The Java assigns this to its own baseUnicodeString, not the new view's, so
                // this view then holds the wrong code points (ARCHITECTURE.md, Differences).
                sv._baseUnicodeString = us1.Concat(us2);
            }
            return sv;
        }
        return new UnicodeBuilder().Append(this).Append(other).ToUnicodeString();
    }

    /// <summary>
    /// Compares as <see cref="UnicodeString.CompareTo"/>, except that two views that have both
    /// been converted are compared by UTF-16 code unit, as the Java does.
    /// </summary>
    protected override int CompareToCore(UnicodeString other) =>
        _baseUnicodeString is not null && other is StringView { _baseUnicodeString: not null } otherView
            ? string.CompareOrdinal(_baseString, otherView._baseString)
            : base.CompareToCore(other);

    /// <inheritdoc/>
    protected override bool EqualsCore(UnicodeString other) => other switch
    {
        StringView sv => _baseString == sv._baseString,
        BmpString => _baseString == other.ToString(),
        _ => base.EqualsCore(other),
    };

    /// <summary>The hash code, as for every <see cref="UnicodeString"/> (Java's <c>String.hashCode()</c>).</summary>
    public override int GetHashCode() => StringTool.JavaHashCode(_baseString);

    /// <inheritdoc/>
    public override UnicodeString Economize() => Tidy();

    /// <summary>The .NET string this is a view of.</summary>
    public override string ToString() => _baseString;

    internal override void Copy8Bit(byte[] target, int offset) => Tidy().Copy8Bit(target, offset);

    internal override void Copy16Bit(char[] target, int offset) => Tidy().Copy16Bit(target, offset);

    internal override void Copy24Bit(byte[] target, int offset) => Tidy().Copy24Bit(target, offset);
}
