// New in the port: tests of the members that the files ported "in part" had left out, each
// checked against the Java source: the dynamic context's error reporter, ExpressionVisitor's
// early evaluation context, RetainedStaticContext's base URI as a URI, RecordType's arity,
// Navigator's copy to an outputter and its paths with remembered numbers, and push evaluation
// of any expression and of xsl:source-document.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Value;

namespace Sagain.Tests;

public class RemainingMembersTests
{
    private readonly Configuration _config = new();

    private INodeInfo Doc(string xml) => _config.BuildDocumentTree(new StringReader(xml), "urn:doc").RootNode;

    private sealed class ListReporter : IErrorReporter
    {
        public List<IXmlProcessingError> Reported { get; } = [];

        public void Report(IXmlProcessingError processingError) => Reported.Add(processingError);
    }

    private static List<IItem> Items(SequenceCollector seq)
    {
        var list = new List<IItem>();
        for (var it = seq.Iterate(); it.Next() is { } item;)
        {
            list.Add(item);
        }
        return list;
    }

    [Fact]
    public void TheErrorReporterIsTheControllersUnlessOneIsSet()
    {
        // Java XPathContextMajor.getErrorReporter: errorReporter == null ? controller.getErrorReporter() : errorReporter.
        var controller = new Controller(_config);
        var context = controller.NewXPathContext();
        Assert.Same(controller.ErrorReporter, context.ErrorReporter);
        var reporter = new ListReporter();
        context.SetErrorReporter(reporter);
        Assert.Same(reporter, context.ErrorReporter);
        context.SetErrorReporter(null);
        Assert.Same(controller.ErrorReporter, context.ErrorReporter);
    }

    [Fact]
    public void ContextsMadeFromAContextKeepItsErrorReporter()
    {
        // Java XPathContextMajor.newContext copies errorReporter; XPathContextMinor.getErrorReporter
        // asks its caller.
        var context = new Controller(_config).NewXPathContext();
        var reporter = new ListReporter();
        context.SetErrorReporter(reporter);
        Assert.Same(reporter, context.NewMinorContext().ErrorReporter);
        Assert.Same(reporter, context.NewContext().ErrorReporter);
        Assert.Same(reporter, context.NewMinorContext().NewContext().ErrorReporter);
        Assert.Same(reporter, XPathContextMajor.NewContext(context.NewMinorContext()).ErrorReporter);
    }

    [Fact]
    public void AnEarlyEvaluationContextMakesTheConfigurationsErrorReporter()
    {
        // Java EarlyEvaluationContext.getErrorReporter: config.makeErrorReporter().
        var visitor = ExpressionVisitor.Make(new IndependentContext(_config));
        var context = visitor.MakeDynamicContext();
        Assert.IsType<EarlyEvaluationContext>(context);
        Assert.IsType<StandardErrorReporter>(context.ErrorReporter);
    }

    [Fact]
    public void AnXPathDynamicContextCanHaveItsOwnErrorReporter()
    {
        var exp = new XPathEvaluator(_config).CreateExpression("1");
        var dc = exp.CreateDynamicContext();
        var reporter = new ListReporter();
        dc.ErrorReporter = reporter;
        Assert.Same(reporter, dc.ErrorReporter);
        Assert.Same(reporter, dc.XPathContextObject.ErrorReporter);
    }

    [Fact]
    public void TheStaticBaseUriIsAUriWhenItIsValid()
    {
        // Java RetainedStaticContext.getStaticBaseUri.
        var rsc = new RetainedStaticContext(_config);
        Assert.Null(rsc.GetStaticBaseUri());
        rsc.StaticBaseUriString = "http://example.com/a/b.xsl";
        Assert.Equal("http://example.com/a/b.xsl", rsc.GetStaticBaseUri()!.ToString());
        Assert.Equal("http://example.com/a/c", rsc.GetStaticBaseUri()!.Resolve("c").ToString());
        rsc.StaticBaseUriString = "http://example.com/a b";
        var e = Assert.Throws<XPathException>(() => rsc.GetStaticBaseUri());
        Assert.Equal("Supplied static base URI http://example.com/a b is not a valid URI", e.Message);
    }

    [Fact]
    public void ARetainedStaticContextFromAStaticContextEscapesItsBaseUri()
    {
        // Java ExpressionTool.getBaseURI: an invalid base URI is tried again after iri-to-uri.
        var env = new IndependentContext(_config) { BaseUri = "http://example.com/a b/c.xsl" };
        var rsc = new RetainedStaticContext(env);
        Assert.Equal("http://example.com/a b/c.xsl", rsc.StaticBaseUriString);
        Assert.Equal("http://example.com/a%20b/c.xsl", rsc.GetStaticBaseUri()!.ToString());
    }

    [Fact]
    public void ABaseUriFromNoStaticBaseUriIsTheCurrentDirectory()
    {
        // Java ExpressionTool.getCurrentDirectory: user.dir as a file URI ending in "/".
        var dir = ExpressionTool.GetCurrentDirectory()!;
        Assert.StartsWith("file:/", dir, StringComparison.Ordinal);
        Assert.EndsWith("/", dir, StringComparison.Ordinal);
    }

    [Fact]
    public void ARecordTypeAsAFunctionTakesOneArgument()
    {
        Assert.Equal(1, new RecordType().Arity);
    }

    [Fact]
    public void ANodeIsCopiedToAnOutputter()
    {
        // Java Navigator.copy(NodeInfo, Outputter, int, Location).
        var doc = Doc("<a xmlns='urn:x' xmlns:p='urn:p' k='v'><b>t</b><!--c--><?pi d?></a>");
        var a = (INodeInfo)doc.IterateChildAxis(null).Next()!;
        foreach (var (options, keepsP) in new[] { (CopyOptions.AllNamespaces, true), (0, false) })
        {
            var controller = new Controller(_config);
            var seq = controller.AllocateSequenceOutputter();
            var output = new ComplexContentOutputter(seq);
            output.Open();
            Navigator.Copy(a, output, options, Loc.None);
            output.Close();
            var copy = (INodeInfo)Items(seq).Single();
            Assert.Equal("a", copy.LocalPart);
            Assert.Equal("urn:x", copy.NamespaceUri.ToString());
            Assert.Equal("v", copy.GetAttributeValue(NamespaceUri.Null, "k"));
            Assert.Equal(a.StringValue, copy.StringValue);
            // With ALL_NAMESPACES, the unused p is copied too; without, only the namespace the
            // element's name uses.
            Assert.Equal(keepsP, copy.AllNamespaces!.GetNamespaceUri("p") is not null);
            var children = copy.Children().Select(c => c.NodeKind).ToList();
            Assert.Equal([1, 8, 7], children);
        }
    }

    [Fact]
    public void AnAttributeAndATextNodeAreCopiedToAnOutputter()
    {
        var doc = Doc("<a k='v'>t</a>");
        var a = (INodeInfo)doc.IterateChildAxis(null).Next()!;
        var controller = new Controller(_config);
        var seq = controller.AllocateSequenceOutputter();
        var output = new ComplexContentOutputter(seq);
        output.Open();
        Navigator.Copy((INodeInfo)a.IterateAttributeAxis(null).Next()!, output, 0, Loc.None);
        Navigator.Copy((INodeInfo)a.IterateChildAxis(null).Next()!, output, 0, Loc.None);
        output.Close();
        var items = Items(seq);
        Assert.Equal(2, items.Count);
        Assert.Equal("v", items[0].StringValue);
        Assert.Equal(2, ((INodeInfo)items[0]).NodeKind);
        Assert.Equal("t", items[1].StringValue);
    }

    [Fact]
    public void APathWithAContextRemembersTheNumbers()
    {
        // Java Navigator.getPath(node, context): getNumberSimple(node, context) remembers each number.
        var doc = Doc("<r><a/><a/><a><b/></a></r>");
        var r = (INodeInfo)doc.IterateChildAxis(null).Next()!;
        var third = r.Children().ElementAt(2);
        var controller = new Controller(_config);
        var context = controller.NewXPathContext();
        Assert.Equal("/r/a[3]", Navigator.GetPath(third, context));
        Assert.Equal(3, controller.GetRememberedNumber(third));
        Assert.Equal("/r/a[3]", Navigator.GetPath(third));
    }

    [Fact]
    public void AnyExpressionCanBePushed()
    {
        // Java Expression.process: an expression with no push evaluator of its own is iterated,
        // or evaluated as one item, and each item appended.
        var controller = new Controller(_config);
        var context = controller.NewXPathContext();
        var exp = new XPathEvaluator(_config).CreateExpression("(1, 2, 3)").InternalExpression;
        var seq = controller.AllocateSequenceOutputter();
        exp.Process(new ComplexContentOutputter(seq), context);
        Assert.Equal(["1", "2", "3"], Items(seq).Select(i => i.StringValue));
    }

    [Fact]
    public void SourceDocumentPushesItsBodyWithTheDocumentAsTheContextItem()
    {
        // Java SourceDocument.push.
        var path = Path.Combine(Path.GetTempPath(), "sagain-source-doc-" + Guid.NewGuid() + ".xml");
        File.WriteAllText(path, "<doc><x>1</x><x>2</x></doc>");
        try
        {
            var env = new IndependentContext(_config);
            var body = new XPathEvaluator(_config).CreateExpression("count(//x)").InternalExpression;
            var href = Literal.MakeLiteral(new StringValue(new Uri(path).AbsoluteUri));
            var instr = new SourceDocument(href, body, null, null);
            instr.SetRetainedStaticContext(new RetainedStaticContext(env));
            var controller = new Controller(_config);
            var context = controller.NewXPathContext();
            var seq = controller.AllocateSequenceOutputter();
            instr.Push(new ComplexContentOutputter(seq), context);
            Assert.Equal(["2"], Items(seq).Select(i => i.StringValue));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
