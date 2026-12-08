// New in the port: tests of XQuery's "import module" (XQueryParser.applyModuleImport,
// QueryModule.makeQueryModule, StandardModuleURIResolver and QueryReader), with library
// modules in files. The answers were checked against Saxon-HE 13.1's Java, which the
// reference queries can't do, as they have no files to import.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Query;
using Saxon.Trans;

namespace Saxon.Tests.Query;

public sealed class ModuleImportTests : IDisposable
{
    private readonly Configuration _config = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "xsltsharp-modules-" + Guid.NewGuid().ToString("N"));

    public ModuleImportTests()
    {
        Directory.CreateDirectory(_dir);
        Write("lib.xqm", """
            module namespace m = "urn:m";
            declare variable $m:v := 42;
            declare function m:f($x) { $x * 2 };
            declare %private function m:p() { 1 };
            """);
        Write("other.xqm", """
            module namespace o = "urn:other";
            declare function o:g() { 1 };
            """);
        Write("main.xq", "1 + 1");
        Write("cycle1.xqm", $$"""
            module namespace a = "urn:a";
            import module namespace b = "urn:b" at "{{Uri("cycle2.xqm")}}";
            declare function a:f() { 1 };
            declare function a:g() { b:f() };
            """);
        Write("cycle2.xqm", $$"""
            module namespace b = "urn:b";
            import module namespace a = "urn:a" at "{{Uri("cycle1.xqm")}}";
            declare function b:f() { a:f() + 1 };
            """);
        File.WriteAllBytes(Path.Combine(_dir, "latin.xqm"), Encoding.GetEncoding(28591).GetBytes(
            "xquery version \"3.1\" encoding \"ISO-8859-1\";\nmodule namespace l = \"urn:latin\";\ndeclare function l:s() { \"café\" };\n"));
        File.WriteAllBytes(Path.Combine(_dir, "utf16.xqm"), Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(
            "module namespace u = \"urn:u16\"; declare function u:s() { \"été\" };")).ToArray());
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(_dir, name), text);

    private string Uri(string name) => new Uri(Path.Combine(_dir, name)).AbsoluteUri;

    private string Run(string query, IModuleUriResolver? resolver = null)
    {
        var sqc = new StaticQueryContext(_config) { WarningHandler = (message, code, location) => { }, ModuleUriResolver = resolver };
        var exp = sqc.CompileQuery(query);
        var iter = exp.Iterator(new DynamicQueryContext(_config));
        var items = new List<string>();
        for (var it = iter.Next(); it is not null; it = iter.Next())
        {
            items.Add(it.StringValue.ToString());
        }
        return string.Join(" ", items);
    }

    private string? ErrorCode(string query) =>
        Assert.Throws<XPathException>(() => Run(query)).ErrorCodeQName?.LocalPart;

    [Fact]
    public void AnImportedModuleGivesItsFunctionsAndVariables() =>
        Assert.Equal("84", Run($"import module namespace m = \"urn:m\" at \"{Uri("lib.xqm")}\"; m:f($m:v)"));

    [Fact]
    public void TwoModulesCanBeImported() =>
        Assert.Equal("2", Run($"import module namespace m = \"urn:m\" at \"{Uri("lib.xqm")}\"; " +
                              $"import module namespace o = \"urn:other\" at \"{Uri("other.xqm")}\"; m:f(o:g())"));

    [Fact]
    public void ModulesCanImportEachOther() =>
        Assert.Equal("2", Run($"import module namespace a = \"urn:a\" at \"{Uri("cycle1.xqm")}\"; a:g()"));

    [Fact]
    public void APrivateFunctionCantBeCalledFromAnotherModule() =>
        Assert.Equal("XPST0017", ErrorCode($"import module namespace m = \"urn:m\" at \"{Uri("lib.xqm")}\"; m:p()"));

    [Fact]
    public void AModuleForAnotherNamespaceIsAnError() =>
        Assert.Equal("XQST0059", ErrorCode($"import module namespace m = \"urn:wrong\" at \"{Uri("lib.xqm")}\"; 1"));

    [Fact]
    public void AMainModuleCantBeImported() =>
        Assert.Equal("XPST0003", ErrorCode($"import module namespace m = \"urn:m\" at \"{Uri("main.xq")}\"; 1"));

    [Fact]
    public void AModuleIsReadInTheEncodingItDeclares() =>
        Assert.Equal("99 97 102 233",
            Run($"import module namespace l = \"urn:latin\" at \"{Uri("latin.xqm")}\"; string-to-codepoints(l:s())"));

    [Fact]
    public void AModuleWithAUtf16ByteOrderMarkIsRead() =>
        Assert.Equal("233 116 233",
            Run($"import module namespace u = \"urn:u16\" at \"{Uri("utf16.xqm")}\"; string-to-codepoints(u:s())"));

    [Fact]
    public void AModuleUriResolverCanSupplyTheModule()
    {
        var resolver = new TextResolver("module namespace t = \"urn:t\"; declare function t:f() { \"from the resolver\" };");
        Assert.Equal("from the resolver", Run("import module namespace t = \"urn:t\"; t:f()", resolver));
    }

    [Fact]
    public void AModuleThatCantBeFoundIsXQST0059()
    {
        // SAXON-BUGS.md 73: the Java falls back to reading the module namespace as a URI, gets a
        // source with nothing to read, and fails with an I/O error that has no error code.
        Assert.Equal("XQST0059", ErrorCode($"import module namespace m = \"urn:m\" at \"{Uri("nothere.xqm")}\"; 1"));
        Assert.Equal("XQST0059", ErrorCode("import module namespace m = \"urn:m\"; 1"));
    }

    private sealed class TextResolver(string text) : IModuleUriResolver
    {
        public StreamSource[]? Resolve(string? moduleUri, string? baseUri, string[] locations) =>
            [new StreamSource(new StringReader(text), "urn:t-module")];
    }
}
