using Sagain.Str;

namespace Sagain.Tests.Str;

/// <summary>
/// The port's own API (operators, .NET conventions) and its deliberate differences from the
/// Java (ARCHITECTURE.md, "Differences"). Behaviour shared with the Java is checked against the
/// Java itself in <see cref="StrReferenceTests"/>.
/// </summary>
public class UnicodeStringTests
{
    private static readonly UnicodeString[] SameText =
    [
        StringView.Of("a\u00E9\U0001F600"),
        StringView.Tidy("a\u00E9\U0001F600"),
        new Twine24(['a', 0xe9, 0x1F600]),
        ZenoString.Empty.Concat(StringView.Tidy("a\u00E9")).Concat(new UnicodeChar(0x1F600)),
        new UnicodeBuilder().Append('a').Append(0xe9).Append(0x1F600).ToUnicodeString(),
    ];

    [Fact]
    public void LengthsAndPositionsCountCodePoints()
    {
        var s = StringView.Of("a\U0001F600b");
        Assert.Equal(4, "a\U0001F600b".Length); // UTF-16 code units
        Assert.Equal(3, s.Length);
        Assert.Equal(0x1F600, s.CodePointAt(1));
        Assert.Equal('b', s.CodePointAt(2));
        Assert.Equal(new[] { 0x61, 0x1F600, 0x62 }, s.CodePoints());
        Assert.Equal("\U0001F600b", s.Substring(1).ToString());
        Assert.Equal(1, s.IndexOf(0x1F600));
    }

    [Fact]
    public void EveryImplementationIsEqualWithTheSameHashCode()
    {
        foreach (var a in SameText)
        {
            foreach (var b in SameText)
            {
                Assert.True(a.Equals(b), $"{a.GetType().Name} equals {b.GetType().Name}");
                Assert.True(a == b);
                Assert.False(a != b);
                Assert.Equal(0, a.CompareTo(b));
                Assert.Equal(a.GetHashCode(), b.GetHashCode());
            }
        }
        var set = new HashSet<UnicodeString>(SameText);
        Assert.Single(set);
        Assert.Contains(StringView.Of("a\u00E9\U0001F600"), set);
    }

    [Fact]
    public void TheHashCodeIsJavas()
    {
        // Java: "a\u00e9\uD83D\uDE00".hashCode() == 4_886_539 (UTF-16 code units, 31 * h + c).
        Assert.Equal(4_886_539, StringView.Of("a\u00E9\U0001F600").GetHashCode());
        Assert.Equal(99_162_322, StringView.Tidy("hello").GetHashCode());
    }

    [Fact]
    public void OrderingIsByCodePointAndNullComesFirst()
    {
        var a = StringView.Tidy("a");
        var b = StringView.Tidy("b");
        var astral = new Twine24([0x10000]);
        var highBmp = new Twine24([0xFFFF]);
        Assert.True(a < b);
        Assert.True(b > a);
        Assert.True(a <= StringView.Tidy("a"));
        Assert.True(highBmp < astral); // code point order (UTF-16 order would say the opposite)
        Assert.True(a.CompareTo(null) > 0);
        Assert.True(null < a);
        Assert.False(a == null);
        UnicodeString? none = null;
        Assert.True(none == null);
        Assert.Equal(
            ["", "a", "ab", "b", "\uffff", "\U00010000"],
            new[] { "\U00010000", "b", "", "\uffff", "ab", "a" }
                .Select(s => new Twine24([.. StringTool.CodePoints(s)]))
                .OrderBy(s => s)
                .Select(s => s.ToString()));
    }

    [Fact]
    public void OutOfRangePositionsThrowArgumentOutOfRange()
    {
        foreach (var s in SameText)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => s.CodePointAt(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Substring(2, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Substring(0, 4));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => EmptyUnicodeString.Instance.CodePointAt(0));
    }

    [Fact]
    public void AnUnmatchedSurrogateIsAnErrorWhenEnumerated()
    {
        var codePoints = StringTool.CodePoints("a\ud800b");
        Assert.Throws<InvalidOperationException>(() => codePoints.ToList());
    }

    [Fact]
    public void CodePointsAreLazy()
    {
        var big = new UnicodeBuilder();
        for (var k = 0; k < 200_000; k++)
        {
            big.Append('x');
        }
        var s = big.ToUnicodeString();
        Assert.IsType<SegmentedString>(s);
        Assert.Equal('x', s.CodePoints().First());
    }

    [Fact]
    public void FromLongFormatsAsJavaDoes()
    {
        Assert.Equal("-9223372036854775808", UnicodeString.FromLong(long.MinValue).ToString());
        Assert.Equal("1234567", UnicodeString.FromLong(1234567).ToString());
        Assert.IsType<Twine8>(UnicodeString.FromLong(-5));
    }

    [Fact]
    public void WhitespaceWritesItselfCompactly()
    {
        var ws = "\n\n  \t".ToCharArray();
        var cw = Assert.IsType<CompressedWhitespace>(StringTool.Compress(ws, 0, ws.Length, true));

        var plain = new UnicodeBuilder();
        cw.Write(plain);
        Assert.Equal("\n\n  \t", plain.ToString());

        var special = new bool[128];
        special['\n'] = true;
        special['\t'] = true;
        var escaped = new UnicodeBuilder();
        cw.WriteEscape(special, escaped);
        Assert.Equal("&#xA;&#xA;  &#x9;", escaped.ToString());

        var indent = new UnicodeBuilder();
        IndentWhitespace.Of(1, 4).WriteEscape(special, indent);
        Assert.Equal("&#xA;    ", indent.ToString());
    }

    [Fact]
    public void ZenoStringWritesItsSegments()
    {
        var z = ZenoString.Of(StringView.Tidy("abc")).ConcatZeno(StringView.Tidy("\u03A9\U0001F600"));
        var builder = new UnicodeBuilder();
        z.WriteSegments(builder);
        Assert.Equal("abc\u03A9\U0001F600", builder.ToString());
    }

    [Fact]
    public void TheBuilderClearsAndCountsCodePoints()
    {
        var b = new UnicodeBuilder();
        Assert.True(b.IsEmpty);
        b.Append("x\U0001F600").Append('y').Append([0x7A, 0x3A9]);
        Assert.Equal(5, b.Length);
        Assert.Equal("x\U0001F600yz\u03A9", b.ToString());
        b.Clear();
        Assert.True(b.IsEmpty);
        Assert.Same(EmptyUnicodeString.Instance, b.ToUnicodeString());
    }

    [Fact]
    public void ExpandWidensCodePoints()
    {
        Assert.Equal(new byte[] { 0, 0xe9, 0, 0x41, 0, 0 }, UnicodeBuilder.Expand([0xe9, 0x41], 0, 2, 1, 2, 3));
        Assert.Equal(new byte[] { 0, 0, 0xe9 }, UnicodeBuilder.Expand1To3([0xe9], 0, 1, 1));
        Assert.Equal(new byte[] { 0, 0x03, 0xA9 }, UnicodeBuilder.Expand2To3([0x03, 0xA9], 0, 2, 1));
        Assert.Throws<ArgumentException>(() => UnicodeBuilder.Expand([1], 0, 1, 3, 4, 1));
    }

    // Deliberate differences from the Java (ARCHITECTURE.md, "Differences"). Each test names
    // what the Java does instead, as checked against the Java reference build.

    [Fact]
    public void ConcatenatingStringViewsLeavesThemUnchanged()
    {
        // Java: x keeps "ab" as its string but "abcd" as its code points (length 4).
        var x = StringView.Of("ab");
        var y = StringView.Of("cd");
        x.Tidy();
        y.Tidy();
        var xy = x.Concat(y);
        Assert.Equal(2, x.Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => x.CodePointAt(3));
        Assert.Equal("abcd", xy.ToString());
        Assert.Equal(4, xy.Length);
        Assert.Equal('d', xy.CodePointAt(3));
    }

    [Fact]
    public void IndentWhitespaceHasNoCodePointPastItsEnds()
    {
        // Java: codePointAt(-1) and codePointAt(length) give a space.
        var iw = IndentWhitespace.Of(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => iw.CodePointAt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => iw.CodePointAt(2));
    }

    [Fact]
    public void AnEmptySegmentedStringHasLengthZero()
    {
        // Java: length() throws ArrayIndexOutOfBoundsException.
        var empty = SegmentedString.Of(EmptyUnicodeString.Instance);
        Assert.Equal(0, empty.Length);
        Assert.True(empty.IsEmpty);
        Assert.Equal(-1, empty.IndexOf('a', 0));
    }

    [Fact]
    public void ExpandingBytesToCharsKeepsLatin1()
    {
        // Java: (char) of a signed byte, so 0xE9 becomes U+FFE9.
        Assert.Equal(['\u00E9', 'A'], UnicodeBuilder.ExpandBytesToChars([0xe9, 0x41], 0, 2));
    }

    [Fact]
    public void ExpandWithoutWideningCopiesFromStartToEnd()
    {
        // Java: copies end * oldWidth bytes from start, so here it reads past the array and
        // throws ArrayIndexOutOfBoundsException.
        Assert.Equal(new byte[] { 0x42, 0x43 }, UnicodeBuilder.Expand([0x41, 0x42, 0x43], 1, 3, 1, 1, 0));
    }

    [Fact]
    public void Twine8FromCharsChecksAndCopiesFromTheStart()
    {
        // Java: Twine8(char[], start, len) writes chars[start..len) to bytes[start..len), so a
        // start above 0 leaves zeros and drops characters; here it takes a span.
        char[] chars = ['x', 'a', 'b'];
        Assert.Equal("ab", new Twine8(chars.AsSpan(1, 2)).ToString());
        Assert.Throws<ArgumentException>(() => new Twine8("a\u0100".AsSpan()));
    }
}
