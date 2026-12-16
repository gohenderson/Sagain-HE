// New in the port: tests that documents in the legacy encodings Java's XML parser reads
// (windows-1252, ISO-8859-2, Shift_JIS and the rest) are read on every .NET, where .NET 6 and
// later need the code pages registered (ARCHITECTURE.md, "Differences").
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;

namespace Sagain.Tests.Api;

public sealed class LegacyEncodingTests : IDisposable
{
    private readonly Processor _proc = new(false);
    private readonly string _dir = Directory.CreateDirectory(
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "saxon-encoding-" + Guid.NewGuid())).FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    // Each encoding, the bytes of some text in it, and the code points of that text. The
    // bytes are written out so the test doesn't itself need the code pages.
    public static TheoryData<string, byte[], string> Encodings => new()
    {
        { "windows-1252", [0x80, 0xE9], "8364 233" },
        { "ISO-8859-2", [0xB1, 0xE8], "261 269" },
        { "ISO-8859-15", [0xA4, 0xBD], "8364 339" },
        { "Shift_JIS", [0x93, 0xFA, 0x96, 0x7B], "26085 26412" },
        { "EUC-JP", [0xC6, 0xFC, 0xCB, 0xDC], "26085 26412" },
        { "KOI8-R", [0xD0, 0xD2, 0xC9], "1087 1088 1080" },
        { "GB18030", [0xD6, 0xD0, 0xCE, 0xC4], "20013 25991" },
        { "Big5", [0xA4, 0xA4, 0xA4, 0xE5], "20013 25991" },
    };

    private static byte[] Document(string encoding, byte[] text) =>
    [
        .. Encoding.ASCII.GetBytes("<?xml version=\"1.0\" encoding=\"" + encoding + "\"?><a>"),
        .. text,
        .. Encoding.ASCII.GetBytes("</a>"),
    ];

    private string CodePoints(XdmNode doc) =>
        _proc.NewXPathCompiler().EvaluateSingle("string-join(string-to-codepoints(.), ' ')", doc)!.ToString();

    [Theory]
    [MemberData(nameof(Encodings))]
    public void ADocumentIsBuiltFromAStream(string encoding, byte[] text, string expected)
    {
        using var input = new MemoryStream(Document(encoding, text));
        Assert.Equal(expected, CodePoints(_proc.NewDocumentBuilder().Build(input)));
    }

    [Theory]
    [MemberData(nameof(Encodings))]
    public void ADocumentIsBuiltFromAFile(string encoding, byte[] text, string expected)
    {
        var path = System.IO.Path.Combine(_dir, "a.xml");
        File.WriteAllBytes(path, Document(encoding, text));
        Assert.Equal(expected, CodePoints(_proc.NewDocumentBuilder().Build(new Uri(path))));
    }

    [Theory]
    [MemberData(nameof(Encodings))]
    public void ADocumentIsReadByTheDocFunction(string encoding, byte[] text, string expected)
    {
        var path = System.IO.Path.Combine(_dir, "a.xml");
        File.WriteAllBytes(path, Document(encoding, text));
        var compiler = _proc.NewXPathCompiler();
        compiler.DeclareVariable(new QName("uri"));
        var selector = compiler.Compile("string-join(string-to-codepoints(doc($uri)), ' ')").Load();
        selector.SetVariable(new QName("uri"), new XdmAtomicValue(new Uri(path).AbsoluteUri));
        Assert.Equal(expected, selector.EvaluateSingle()!.ToString());
    }
}
