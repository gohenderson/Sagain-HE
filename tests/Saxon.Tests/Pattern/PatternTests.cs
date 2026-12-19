// New in the port: tests of the .NET API of XSLT patterns (Sagain.Pattern) and of what the
// reference checks (PatternReferenceTests) don't reach: selecting a document's matching nodes,
// copies and equality, and dynamic errors while matching.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Tests.Pattern;

public sealed class PatternTests : IDisposable
{
    private const string Doc =
        "<doc xml:id='d'><a xml:id='a1'>t<b xml:id='b1'/><b xml:id='b2'/></a><a xml:id='a2'><b xml:id='b3'/></a></doc>";

    private readonly StringWriter _log = new();
    private readonly Configuration _config;

    public PatternTests() => _config = new Configuration { Logger = new StandardLogger(_log) };

    public void Dispose() => _log.Dispose();

    private MatchPattern Compile(string pattern)
    {
        var env = new IndependentContext(_config) { WarningHandler = (message, code, location) => { } };
        var pat = MatchPattern.Make(pattern, env, null);
        var visitor = ExpressionVisitor.Make(env);
        var cisi = _config.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional);
        pat = pat.TypeCheckPattern(visitor, cisi).OptimizePattern(visitor, cisi);
        pat.AllocateSlots(new SlotManager(), 0);
        return pat;
    }

    private (ITreeInfo Tree, Expr.XPathContextMajor Context) Setup()
    {
        var tree = _config.BuildDocumentTree(new StringReader(Doc), null);
        var context = new Controller(_config, null).NewXPathContext();
        context.OpenStackFrame(1);
        return (tree, context);
    }

    private static List<string> Paths(ISequenceIterator iter)
    {
        var list = new List<string>();
        for (var it = iter.Next(); it is not null; it = iter.Next())
        {
            list.Add(Navigator.GetPath((INodeInfo)it));
        }
        return list;
    }

    [Theory]
    [InlineData("b", "/doc/a[1]/b[1] /doc/a[1]/b[2] /doc/a[2]/b[1]")]
    [InlineData("a/b[2]", "/doc/a[1]/b[2]")]
    [InlineData("@xml:id", "/doc/@xml:id /doc/a[1]/@xml:id /doc/a[1]/b[1]/@xml:id /doc/a[1]/b[2]/@xml:id /doc/a[2]/@xml:id /doc/a[2]/b[1]/@xml:id")]
    [InlineData("text()", "/doc/a[1]/text()[1]")]
    [InlineData("/", "/")]
    [InlineData("id('b2 a2')", "/doc/a[1]/b[2] /doc/a[2]")]
    [InlineData("b | @xml:id[.='d']", "/doc/@xml:id /doc/a[1]/b[1] /doc/a[1]/b[2] /doc/a[2]/b[1]")]
    public void SelectNodesGivesTheNodesThatMatch(string pattern, string expected)
    {
        var (tree, context) = Setup();
        var selected = Paths(Compile(pattern).SelectNodes(tree, context));
        Assert.Equal(expected, string.Join(" ", selected.OrderBy(p => p, StringComparer.Ordinal)));
    }

    [Fact]
    public void ACopyIsEqualToTheOriginal()
    {
        foreach (var text in new[] { "a/b", "b[@xml:id='b2']", "a//b", "b[2]", "b[position() > 1]", "a | b", ".[@xml:id]", "b except b[1]" })
        {
            var pat = Compile(text);
            var copy = pat.CopyPattern(new RebindingMap());
            Assert.True(pat.IsEqual(copy), text);
            Assert.Equal(pat.GetHashCode(), copy.GetHashCode());
            Assert.Equal(pat.DefaultPriority, copy.DefaultPriority);
        }
    }

    [Fact]
    public void AUnionEqualsTheSameUnionInAnotherOrder() =>
        Assert.True(Compile("a | b | c").IsEqual(Compile("c | a | b")));

    [Fact]
    public void TheOriginalTextIsThePatternsText()
    {
        var pat = Compile("a/b");
        Assert.Equal("element(Q{}a)/element(Q{}b)", pat.ToString());
        pat.OriginalText = "a/b";
        Assert.Equal("a/b", pat.ToString());
        Assert.Equal("element(Q{}a)/element(Q{}b)", pat.Reconstruct());
    }

    [Fact]
    public void ADynamicErrorWhileMatchingIsAWarningAndNoMatch()
    {
        var (tree, context) = Setup();
        var pat = Compile("b[xs:integer(@xml:id) = 1]");
        var b1 = (INodeInfo)tree.SelectId("b1", false)!;
        Assert.False(pat.MatchesItem(b1, context));
        Assert.Contains("FORG0001", _log.ToString(), StringComparison.Ordinal);
        // The controller's error reporter wraps the message, as the Java's does
        Assert.Contains("An error occurred matching pattern {",
            System.Text.RegularExpressions.Regex.Replace(_log.ToString(), @"\s+", " "), StringComparison.Ordinal);
    }

    [Fact]
    public void ADynamicErrorWhileMatchingIsThrownWhenThePatternIsntRecoverable()
    {
        var (tree, context) = Setup();
        var pat = Compile("b[xs:integer(@xml:id) = 1]");
        pat.IsRecoverable = false;
        var b1 = (INodeInfo)tree.SelectId("b1", false)!;
        var e = Assert.ThrowsAny<XPathException>(() => pat.MatchesItem(b1, context));
        Assert.Equal("FORG0001", e.ErrorCodeQName!.LocalPart);
    }

    [Fact]
    public void APatternsEffectiveBooleanValueIsWhetherTheContextItemMatches()
    {
        var (tree, context) = Setup();
        var pat = Compile("a[b]");
        var a2 = (INodeInfo)tree.SelectId("a2", false)!;
        context.CurrentIterator = new ManualIterator(a2);
        Assert.True(pat.EffectiveBooleanValue(context));
        context.CurrentIterator = new ManualIterator(tree.RootNode);
        Assert.False(pat.EffectiveBooleanValue(context));
    }

    [Fact]
    public void ATypedModeLeavesThePatternAsItIsInSaxonHe()
    {
        var pat = Compile("a/b");
        Assert.Same(pat, pat.ConvertToTypedPattern("strict"));
    }
}
