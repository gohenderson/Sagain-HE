// New in the port: tests of LargeTextBuffer, UnicodeWriterToWriter and the case mappings. (The
// case mappings are also checked against the Java, code point by code point, in
// ValueReferenceTests.)

using System.Text;
using Sagain.Str;

namespace Sagain.Tests.Str;

public class LargeTextBufferTests
{
    // Appends pieces of every width, crossing segment boundaries, and checks every substring
    // against the same text in a .NET string.
    [Fact]
    public void SubstringsMatchTheTextAppended()
    {
        var buffer = new LargeTextBuffer(10);
        var expected = new List<int>();
        var random = new Random(42);
        string[] alphabets = ["abc", "éÿ", "Ω中", "\U0001F600\U00010000"];
        for (var piece = 0; piece < 60; piece++)
        {
            var alphabet = StringTool.CodePoints(alphabets[random.Next(alphabets.Length)]).ToArray();
            var length = piece % 7 == 0 ? 70000 : random.Next(0, 5000);
            var cps = new int[length];
            for (var i = 0; i < length; i++)
            {
                cps[i] = alphabet[random.Next(alphabet.Length)];
            }
            buffer.AppendUnicodeString(new Twine24(cps));
            expected.AddRange(cps);
        }
        Assert.Equal(expected.Count, buffer.Length);
        for (var k = 0; k < 300; k++)
        {
            var start = random.Next(expected.Count);
            var end = Math.Min(expected.Count, start + 1 + random.Next(k % 3 == 0 ? 200000 : 100));
            Assert.Equal(Text(expected, start, end), buffer.Substring(start, end).ToString());
        }
        Assert.Equal(Text(expected, 0, expected.Count), buffer.Substring(0, expected.Count).ToString());
    }

    [Fact]
    public void SetLengthTruncates()
    {
        var buffer = new LargeTextBuffer(0);
        buffer.AppendUnicodeString(StringView.Of("hello"));
        buffer.AppendUnicodeString(StringView.Of(" world"));
        buffer.SetLength(5);
        Assert.Equal(5, buffer.Length);
        buffer.AppendUnicodeString(StringView.Of("!"));
        Assert.Equal("hello!", buffer.Substring(0, 6).ToString());
        buffer.SetLength(100);
        Assert.Equal(6, buffer.Length);
        Assert.Equal(0, new LargeTextBuffer(0).Length);
    }

    [Fact]
    public void TheWriterWritesUtf16()
    {
        var sw = new StringWriter();
        var w = new UnicodeWriterToWriter(sw);
        w.Write(StringView.Of("aé"));
        w.WriteCodePoint(0x1F600);
        w.WriteAscii(Encoding.ASCII.GetBytes("xy"));
        w.WriteAscii('z');
        w.WriteRepeatedAscii((byte)'-', 3);
        w.Write("!");
        w.Flush();
        Assert.Equal("aé\U0001F600xyz---!", sw.ToString());
    }

    [Fact]
    public void CaseMappingUsesFullMappings()
    {
        Assert.Equal("STRASSE", ToUpper.Transform(StringView.Of("straße")).ToString());
        Assert.Equal("i̇", ToLower.Transform(StringView.Of("İ")).ToString());
        Assert.Equal("\U00010428", ToLower.Transform(StringView.Of("\U00010400")).ToString());
    }

    private static string Text(List<int> cps, int start, int end)
    {
        var sb = new StringBuilder();
        for (var i = start; i < end; i++)
        {
            sb.Append(char.ConvertFromUtf32(cps[i]));
        }
        return sb.ToString();
    }
}
