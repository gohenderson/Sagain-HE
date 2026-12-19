// New in the port: tests of the XQuery API (Sagain.Query) that the reference answers
// (QueryReferenceTests) can't hold: Java bugs the port doesn't keep, and differences from the
// Java that ARCHITECTURE.md lists.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Om;
using Sagain.Query;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Tests.Query;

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
    public void ARelativeOrderByCollationWithNoBaseUriIsUnknown()
    {
        // SAXON-BUGS.md 66: the Java throws NullPointerException resolving the name against
        // the absent static base URI.
        var e = Assert.Throws<XPathException>(() =>
            Run(Context(), "for $x in (3, 1, 2) order by $x collation \"foo\" return $x"));
        Assert.Equal("XQST0076", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void TheMemoFunctionOptionIsIgnoredAsItsWarningSays()
    {
        // SAXON-BUGS.md 120: the Java warns that the option is ignored under Saxon-HE, but makes
        // the next function a memo function all the same, so its result node is reused.
        var warnings = new List<string?>();
        var sqc = new StaticQueryContext(_config) { WarningHandler = (message, code, location) => warnings.Add(code) };
        var items = Run(sqc, "declare namespace saxon = 'http://saxon.sf.net/'; "
                             + "declare option saxon:memo-function 'true'; "
                             + "declare function local:f($x) { <a/> }; "
                             + "local:f(1) is local:f(1)");
        Assert.Equal("false", Assert.Single(items).StringValue);
        Assert.Contains("SXJX0001", warnings);
    }

    [Fact]
    public void AWindowClauseAfterClausesWithNoTuplesGivesNone()
    {
        // SAXON-BUGS.md 67: the Java reads a base iterator it never made, and throws
        // NullPointerException.
        var items = Run(Context(),
            "for $x in (1 to 3)[. > 5] for tumbling window $w in 1 to 3 start when true() return count($w)");
        Assert.Empty(items);
    }

    [Fact]
    public void EveryWindowIsCheckedAgainstTheWindowVariablesType()
    {
        // SAXON-BUGS.md 68: the Java gives out the last window, ('a'), unchecked, as it ends in
        // the same step as the window before it.
        var e = Assert.Throws<XPathException>(() =>
            Run(Context(), "for tumbling window $w as xs:integer in (1, 'a') start when true() return $w"));
        Assert.Equal("XPTY0004", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void GroupsComeInTheOrderOfTheirFirstTuples()
    {
        // ARCHITECTURE.md, "Differences": the order of groups is implementation-dependent; the
        // Java's is its HashMap's, the port's the order in which each group's first tuple comes.
        var items = Run(Context(), "for $x in (3, 1, 3, 2, 1) group by $x return $x");
        Assert.Equal(["3", "1", "2"], items.Select(i => i.StringValue.ToString()));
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
        // A call that isn't a tail call uses the stack, so the depth that fits depends on the
        // thread's stack: this fits in the 1 MB stack of a .NET Framework test thread on Windows.
        var items = Run(Context(),
            "declare function local:count($n) { if ($n eq 0) then 0 else 1 + local:count($n - 1) }; local:count(1000)");
        Assert.Equal("1000", Assert.Single(items).StringValue);
    }

    [Fact]
    public void TailRecursionDoesNotUseTheStack()
    {
        // A recursive call in a tail position asks the TailCallLoop around the function body to
        // evaluate it again, so a million calls fit in any stack.
        var items = Run(Context(),
            "declare function local:count($n, $acc) { if ($n eq 0) then $acc else local:count($n - 1, $acc + 1) }; local:count(1000000, 0)");
        Assert.Equal("1000000", Assert.Single(items).StringValue);
    }

    [Fact]
    public void AConstructedProcessingInstructionLosesItsLeadingWhitespaceInsideAnElement()
    {
        // SAXON-BUGS.md 69: pushed into an element, the Java keeps the leading whitespace it
        // checks and removes (5 characters, not 3); standalone, it gives 3.
        var items = Run(Context(),
            "string-length(<a>{processing-instruction pi {<x>  abc</x>/string()}}</a>/processing-instruction())");
        Assert.Equal("3", Assert.Single(items).StringValue);
    }

    [Fact]
    public void AComputedNamespacePrefixHasItsWhitespaceRemoved()
    {
        // SAXON-BUGS.md 70: the Java keeps the spaces around a computed prefix, making the
        // namespace " p " (and serializing xmlns: p ="urn:p").
        var items = Run(Context(),
            "serialize(<a>{namespace {<x> p </x>/string()} {'urn:p'}}</a>), name(namespace {<x> p </x>/string()} {'urn:p'})");
        Assert.Equal(["<a xmlns:p=\"urn:p\"/>", "p"], items.Select(i => i.StringValue.ToString()));
    }

    [Fact]
    public void ATryCatchInsideAnElementConstructorCatchesAnErrorAfterSomeOutput()
    {
        // SAXON-BUGS.md 71: the Java pushes the try expression's result straight into the
        // element, and when the error comes after some of it, fails with XTDE3530 (XSLT's
        // rollback-output error) instead of catching it.
        var items = Run(Context(), "serialize(<a>{try { (1, error()) } catch * { 2 }}</a>)");
        Assert.Equal("<a>2</a>", Assert.Single(items).StringValue.ToString());
    }

    [Fact]
    public void ATryCatchCatchesAnErrorInAVariableLiftedOutOfALoop()
    {
        // SAXON-BUGS.md 115: the optimizer lifts 1 div 0 out of the loop into a variable that
        // must be evaluated lazily, and the Java's pull evaluator returns that lazy value from
        // the try unevaluated, so the error comes after the try (FOAR0001).
        var items = Run(Context(), "count(try { for $x in 1 to 3 return 1 div 0 } catch * { 'c' }), " +
            "string-join(try { for $x in 1 to 3 return string(1 div 0) } catch * { 'c' })");
        Assert.Equal(["1", "c"], items.Select(i => i.StringValue.ToString()));
    }

    [Fact]
    public void OnlyTheErrNamespaceVariablesAreErrorVariablesInACatchClause()
    {
        // SAXON-BUGS.md 72: the Java matches the local name only, so that $code, or any
        // variable called code, value and so on, means $err:code in a catch clause.
        var items = Run(Context(), "declare variable $code := 5; try { error() } catch * { $code, $err:code }");
        Assert.Equal(["5", "err:FOER0000"], items.Select(i => i.StringValue.ToString()));
        var e = Assert.Throws<XPathException>(() => Run(Context(), "try { error() } catch * { $code }"));
        Assert.Equal("XPST0008", e.ErrorCodeQName?.LocalPart);
    }
}
