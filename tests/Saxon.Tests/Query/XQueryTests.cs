// New in the port: tests of the XQuery API (Saxon.Query) that the reference answers
// (QueryReferenceTests) can't hold: Java bugs the port doesn't keep, and differences from the
// Java that ARCHITECTURE.md lists.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Om;
using Saxon.Query;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Tests.Query;

public class XQueryTests
{
    private readonly Configuration _config = new();

    private List<IItem> Run(StaticQueryContext sqc, string query)
    {
        var exp = sqc.CompileQuery(query);
        var iter = exp.Iterator(new DynamicQueryContext(_config));
        var items = new List<IItem>();
        for (var it = iter.Next(); it is not null; it = iter.Next())
        {
            items.Add(it);
        }
        return items;
    }

    private StaticQueryContext Context() =>
        new(_config) { WarningHandler = (message, code, location) => { } };

    [Fact]
    public void AGlobalVariableDeclaredWithANodeValueCanBeUsed()
    {
        // SAXON-BUGS.md 64: the Java throws NullPointerException compiling any query, as the
        // literal holding the node has no retained static context.
        var doc = _config.BuildDocumentTree(new StringReader("<w><e>1</e><e>2</e></w>"), null).RootNode;
        var sqc = Context();
        sqc.DeclareGlobalVariable(new StructuredQName("", NamespaceUri.Null, "w"), SequenceType.AnySequence,
            new SequenceExtent<IItem>([doc]), false);
        var items = Run(sqc, "sum($w/w/e)");
        Assert.Equal("3", Assert.Single(items).StringValue);
    }

    [Fact]
    public void ARelativeDefaultCollationWithNoBaseUriIsNotRecognized()
    {
        // SAXON-BUGS.md 65: the Java throws NullPointerException resolving the name against
        // the absent static base URI.
        var e = Assert.Throws<XPathException>(() => Run(Context(), "declare default collation \"foo\"; 1"));
        Assert.Equal("XQST0038", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void AStaticErrorIsThrownWithItsOwnMessage()
    {
        // The Java reports it to the error reporter and then throws "One or more static errors
        // were reported during query analysis" with its code (ARCHITECTURE.md, "Differences").
        var e = Assert.Throws<XPathException>(() => Run(Context(),
            "declare namespace ex = \"http://example.com/a\"; declare namespace ex = \"http://example.com/b\"; 1"));
        Assert.Equal("XQST0033", e.ErrorCodeQName?.LocalPart);
        Assert.Equal("Duplicate declaration of namespace prefix \"ex\"", e.Message);
    }

    [Fact]
    public void RunawayRecursionIsAnErrorNotACrash()
    {
        // .NET can't catch a stack overflow, so a user function call checks the stack first
        // and raises SXLM0001, as the Java does when it catches StackOverflowError.
        var e = Assert.Throws<XPathException.StackOverflow>(() =>
            Run(Context(), "declare function local:f($n) { 1 + local:f($n + 1) }; local:f(0)"));
        Assert.Equal("SXLM0001", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void DeepRecursionWithinTheStackWorks()
    {
        // Tail calls aren't ported, so the depth that fits depends on the thread's stack: this
        // fits in the 1 MB stack of a .NET Framework test thread on Windows.
        var items = Run(Context(),
            "declare function local:count($n, $acc) { if ($n eq 0) then $acc else local:count($n - 1, $acc + 1) }; local:count(1000, 0)");
        Assert.Equal("1000", Assert.Single(items).StringValue);
    }
}
