// New in the port: tests of Java behaviour that the port had left out and now keeps (found by
// the port report's list of unmatched members in heavily tested classes), each checked against
// the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Sxpath;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests;

public class PortGapTests
{
    private readonly Processor _proc = new();

    private Xslt30Transformer Load(string body)
    {
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:output omit-xml-declaration='yes'/>"
                  + "<xsl:template name='xsl:initial-template'>" + body + "</xsl:template></xsl:stylesheet>";
        return _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
    }

    [Fact]
    public void EachTransformationHasItsOwnCurrentDateTime()
    {
        // Java Controller.checkReadiness: currentDateTime is reset at the start of each
        // transformation unless it was set with setCurrentDateTime.
        var tr = Load("<xsl:value-of select='current-dateTime()'/>");
        var first = tr.CallTemplate(null).ToString();
        Thread.Sleep(50);
        var second = tr.CallTemplate(null).ToString();
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void ACurrentDateTimeThatWasSetIsKeptForEveryTransformation()
    {
        var tr = Load("<xsl:value-of select='current-dateTime()'/>");
        tr.UnderlyingController.SetCurrentDateTime(DateTimeValue.Now());
        var first = tr.CallTemplate(null).ToString();
        Thread.Sleep(50);
        Assert.Equal(first, tr.CallTemplate(null).ToString());
    }

    [Fact]
    public void MessageCountsStartAgainForEachTransformation()
    {
        // Java XsltController.clearPerTransformationData clears messageCounters.
        var tr = Load("<xsl:message>m</xsl:message><r/>");
        tr.UnderlyingController.MessageHandler = _ => { };
        tr.CallTemplate(null);
        Assert.Equal(1, tr.UnderlyingController.MessageCounters.Values.Sum());
        tr.CallTemplate(null);
        Assert.Equal(1, tr.UnderlyingController.MessageCounters.Values.Sum());
    }

    [Fact]
    public void AControllerCantBeUsedRecursively()
    {
        // Java Controller.checkReadiness throws IllegalStateException when inUse.
        var tr = Load("<xsl:message>m</xsl:message><r/>");
        var refused = false;
        var nested = true;
        tr.UnderlyingController.MessageHandler = _ =>
        {
            if (nested)
            {
                nested = false;
                var e = Assert.Throws<InvalidOperationException>(() => tr.CallTemplate(null));
                refused = e.Message.Contains("recursively or concurrently", StringComparison.Ordinal);
            }
        };
        Assert.Equal("<r/>", tr.CallTemplate(null).ToString());
        Assert.True(refused);
        // and the controller is free again afterwards
        Assert.Equal("<r/>", tr.CallTemplate(null).ToString());
    }

    [Fact]
    public void ClearingTheDocumentPoolForgetsItsDocuments()
    {
        // Java Controller.clearDocumentPool.
        var tr = Load("<r/>");
        var doc = _proc.NewDocumentBuilder().Build(new StreamSource(new StringReader("<a/>"), null));
        var controller = tr.UnderlyingController;
        controller.DocumentPool.Add(doc.UnderlyingNode.TreeInfo, "urn:a");
        Assert.NotNull(controller.DocumentPool.Find("urn:a"));
        controller.ClearDocumentPool();
        Assert.Null(controller.DocumentPool.Find("urn:a"));
    }

    private static List<string?> ParserWarnings(Configuration config)
    {
        var ev = new XPathEvaluator(config);
        var warnings = new List<string?>();
        ev.StaticContext.WarningHandler = (message, code, location) => warnings.Add(code);
        ev.CreateExpression("true/x");
        return warnings;
    }

    [Fact]
    public void ParserWarningsCanBeSuppressed()
    {
        // Java XPathParser.warning checks Feature.SUPPRESS_XPATH_WARNINGS.
        Assert.Equal(["SXWN9040"], ParserWarnings(new Configuration()));
        var quiet = new Configuration();
        quiet.SetConfigurationProperty(Lib.Feature.SuppressXpathWarnings, true);
        Assert.Empty(ParserWarnings(quiet));
    }

    [Fact]
    public void AFunctionThatCallsFunctionsKeepsItsDeclaredResultType()
    {
        // Java UserFunction.getResultType infers the type from the body only when it contains no
        // user function calls.
        var plain = new UserFunction { Body = Literal.MakeLiteral(Int64Value.MakeIntegerValue(1)) };
        Assert.Equal(BuiltInAtomicType.Integer, plain.ResultType.PrimaryType);
        var call = new UserFunctionCall();
        call.SetStaticType(SequenceType.SingleInteger);
        var calling = new UserFunction { Body = call };
        Assert.Same(SequenceType.AnySequence, calling.ResultType);
    }

    [Theory]
    [InlineData("function-lookup(xs:QName('fn:true'), 0)")]
    [InlineData("apply(concat#2, ['a', 'b'])")]
    [InlineData("for $x in 1 return $x")]
    public void FunctionLookupAndApplyCountAsCallsOnFunctions(string xpath)
    {
        // Java ExpressionTool.refersToVariableOrFunction, which keeps a filter that uses them from
        // being evaluated early.
        var env = new IndependentContext(_proc.Implementation);
        var exp = ExpressionTool.Make(xpath, env, 0, Tokenizer.EndOfInput);
        Assert.True(ExpressionTool.RefersToVariableOrFunction(exp));
    }

    [Fact]
    public void ALiteralRefersToNothing()
    {
        var env = new IndependentContext(_proc.Implementation);
        Assert.False(ExpressionTool.RefersToVariableOrFunction(ExpressionTool.Make("1 + 2", env, 0, Tokenizer.EndOfInput)));
    }

    [Fact]
    public void AFailureMadeFromAnXPathExceptionKeepsItsLocation()
    {
        // Java ValidationFailure.fromException: failure.setLocator(exception.getLocator()).
        var e = new Sagain.Trans.XPathException("bad", "XTDE0001", new Loc("file:///a.xml", 12, 7));
        var f = ValidationFailure.FromException(e);
        Assert.Equal("file:///a.xml", f.SystemId);
        Assert.Equal(12, f.LineNumber);
        Assert.Equal(7, f.ColumnNumber);
        Assert.Equal("XTDE0001", f.ErrorCode);
    }

    [Fact]
    public void AFailureMadeFromAnXPathExceptionWithNoLocationHasNone()
    {
        var f = ValidationFailure.FromException(new Sagain.Trans.XPathException("bad"));
        Assert.Null(f.SystemId);
        Assert.Equal(-1, f.LineNumber);
        Assert.Equal("FORG0001", f.ErrorCode);
    }

    [Fact]
    public void EarlyEvaluationRefusesWhatNeedsADynamicContextAsTheJavaDoes()
    {
        // Java EarlyEvaluationContext.notAllowed(): UnsupportedOperationException caused by a
        // NoDynamicContextException, for setCurrentIterator, setLocalVariable,
        // evaluateLocalVariable, getCurrentGroupIterator and the like.
        var c = new EarlyEvaluationContext(_proc.Implementation);
        var e = Assert.Throws<NotSupportedException>(() => c.SetLocalVariable(0, EmptySequence.Instance));
        Assert.IsType<Sagain.Trans.NoDynamicContextException>(e.InnerException);
        Assert.IsType<Sagain.Trans.NoDynamicContextException>(
            Assert.Throws<NotSupportedException>(() => c.CurrentIterator = null).InnerException);
        Assert.IsType<Sagain.Trans.NoDynamicContextException>(
            Assert.Throws<NotSupportedException>(() => c.EvaluateLocalVariable(0)).InnerException);
        Assert.IsType<Sagain.Trans.NoDynamicContextException>(
            Assert.Throws<NotSupportedException>(() => c.CurrentGroupIterator).InnerException);
        // getCurrentRegexIterator is null, not an error, and isAtLast is XPDY0002.
        Assert.Null(c.CurrentRegexIterator);
        Assert.Equal("XPDY0002", Assert.Throws<Sagain.Trans.XPathException>(() => c.IsAtLast()).ErrorCodeQName!.LocalPart);
    }

    [Fact]
    public void ANodeTypeWithAListTypeAtomizesToTheListsItemType()
    {
        // Java NamedXNodeType.getAtomizedItemType: a list type gives its item type.
        var t = new Sagain.Type.GNode.NamedXNodeType(
            Sagain.Type.SaxonType.Attribute, null, BuiltInListType.Nmtokens, false, _proc.Implementation);
        Assert.Same(BuiltInAtomicType.Nmtoken, t.AtomizedItemType);
    }

    [Fact]
    public void AConfigurationThatStripsAllWhitespaceStripsTheSourceDocument()
    {
        // Java Controller.getSpaceStrippingRule and makeSourceTree: with STRIP_WHITESPACE=all
        // the source is stripped even when the stylesheet has no xsl:strip-space.
        var proc = new Processor();
        proc.Implementation.SetConfigurationProperty(Sagain.Lib.Feature.StripWhitespace, "all");
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:template match='/'><xsl:value-of select='count(//text())'/></xsl:template></xsl:stylesheet>";
        var tr = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        Assert.Same(AllElementsSpaceStrippingRule.Instance, tr.UnderlyingController.SpaceStrippingRule);
        var result = tr.ApplyTemplates(new StringReader("<a> <b/> x </a>"), new Uri("file:///in.xml"));
        Assert.Equal("1", result.ToString());
    }

    [Fact]
    public void AQueryContextRefusesANodeFromAnIncompatibleConfiguration()
    {
        // Java DynamicQueryContext.setContextValue: a node must be built under the same or a
        // compatible configuration.
        var other = new Processor();
        var node = other.NewDocumentBuilder().Build(new StringReader("<a/>"));
        var dqc = new Sagain.Query.DynamicQueryContext(_proc.Implementation);
        Assert.Throws<ArgumentException>(() => dqc.SetContextItem(node.Implementation));
        var mine = _proc.NewDocumentBuilder().Build(new StringReader("<a/>"));
        dqc.SetContextItem(mine.Implementation);
        Assert.Same(mine.Implementation, dqc.ContextItem);
    }

    [Fact]
    public void TheNameOfAMutableNodeIsASnapshotThatARenameDoesNotChange()
    {
        // Java NameOfNode.makeName: a mutable node's name is copied, so renaming the node
        // afterwards leaves the name already taken unchanged.
        var builder = _proc.NewDocumentBuilder();
        builder.TreeModel = Sagain.Api.TreeModel.LinkedTree;
        var doc = builder.Build(new StringReader("<a/>"));
        var a = doc.Children().Single().Implementation;
        Assert.IsAssignableFrom<IMutableNodeInfo>(a);
        var name = NameOfNode.MakeName(a);
        ((IMutableNodeInfo)a).Rename(new FingerprintedQName("", NamespaceUri.Null, "b"), false);
        Assert.Equal("b", a.LocalPart);
        Assert.Equal("a", name.LocalPart);
    }

    [Fact]
    public void AModuleResolvedToAnAugmentedSourceIsReadFromTheSourceItWraps()
    {
        // Java StandardModuleURIResolver.toStreamSource unwraps an AugmentedSource.
        var proc = new Processor();
        proc.Implementation.ResourceResolver = new ModuleResolver();
        var compiler = proc.NewXQueryCompiler();
        var exec = compiler.Compile("import module namespace m='urn:m'; m:f()");
        Assert.Equal("42", exec.Load().EvaluateSingle()!.ToString());
    }

    private sealed class ModuleResolver : IResourceResolver
    {
        public Source? Resolve(Sagain.Lib.ResourceRequest request) =>
            request.Uri == "urn:m"
                ? AugmentedSource.MakeAugmentedSource(new StreamSource(
                    new StringReader("module namespace m='urn:m'; declare function m:f() { 42 };"), "urn:m"))
                : null;
    }

    [Fact]
    public void ANodeTypeWithAUnionOfNamesNormalizesToAChoiceOfTypes()
    {
        // Java NamedXNodeType.normalizeItemType: element(a|b) is element(a) | element(b).
        var config = _proc.Implementation;
        var a = new Sagain.Pattern.QName.LocalQNameTest("a");
        var b = new Sagain.Pattern.QName.LocalQNameTest("b");
        var type = new Sagain.Type.GNode.NamedXNodeType(
            Sagain.Type.SaxonType.Element, new Sagain.Pattern.UnionQNameTest(a, b), config);
        var choice = Assert.IsType<ChoiceItemType>(type.NormalizeItemType());
        Assert.Equal(2, choice.MemberTypes.Count);
        var names = choice.MemberTypes.Cast<Sagain.Type.GNode.NamedXNodeType>().Select(t => t.QNameTest).ToList();
        Assert.Contains(a, names);
        Assert.Contains(b, names);
    }

    [Fact]
    public void TracingExternalFunctionsLogsTheSearchForAFunction()
    {
        // Java FunctionLibraryList.bind: with TRACE_EXTERNAL_FUNCTIONS, the search for a function
        // in a namespace that isn't reserved is logged.
        var proc = new Processor();
        var log = new StringWriter();
        proc.Implementation.Logger = new StandardLogger(log);
        proc.Implementation.SetConfigurationProperty(Sagain.Lib.Feature.TraceExternalFunctions, true);
        proc.NewXQueryCompiler().Compile("declare function local:f() { 1 }; local:f(), count(())");
        var text = log.ToString();
        Assert.Contains("Looking for function Q{http://www.w3.org/2005/xquery-local-functions}f#0", text);
        Assert.Contains("Trying ", text);
        Assert.DoesNotContain("count", text);
    }

    [Fact]
    public void ADocumentTestWithAUnionOfNamesNormalizesToAChoiceOfDocumentTests()
    {
        // Java DocumentNodeType.normalizeItemType: document-node(element(a|b)) is
        // document-node(element(a)) | document-node(element(b)).
        var a = new Sagain.Pattern.QName.LocalQNameTest("a");
        var b = new Sagain.Pattern.QName.LocalQNameTest("b");
        var element = new Sagain.Type.GNode.NamedXNodeType(
            Sagain.Type.SaxonType.Element, new Sagain.Pattern.UnionQNameTest(a, b), _proc.Implementation);
        var type = new Sagain.Type.GNode.DocumentNodeType(element);
        var choice = Assert.IsType<ChoiceItemType>(type.NormalizeItemType());
        Assert.Equal(2, choice.MemberTypes.Count);
        Assert.All(choice.MemberTypes, m => Assert.IsType<Sagain.Type.GNode.DocumentNodeType>(m));
    }

    [Theory]
    [InlineData("map{1:'a'} treat as function(xs:integer) as xs:integer",
        "The supplied map contains an entry with key (1) whose corresponding value (\"a\") is not an instance of the return type in the function signature (xs:integer)")]
    [InlineData("['a'] treat as function(xs:integer) as xs:integer",
        "The supplied array contains an entry (\"a\") is not an instance of the return type in the function signature (xs:integer)")]
    [InlineData("map{1:'a'} treat as function(xs:integer, xs:integer) as xs:integer",
        "The function arity is 2; a map can only be supplied for a function type with arity 1")]
    public void AMapOrArrayThatIsntAFunctionOfTheTypeIsExplained(string query, string explanation)
    {
        // Java SpecificFunctionType.explainMismatch: maps and arrays get their own explanations
        // (messages checked against the Java).
        var ex = Assert.ThrowsAny<SaxonApiException>(() => _proc.NewXQueryCompiler().Compile(query).Load().Evaluate());
        Assert.Contains(explanation, ex.Message.Replace("\n", " "));
    }

    [Fact]
    public void AQueryRunUnderAnIncompatibleConfigurationIsRefused()
    {
        // Java XQueryExpression.iterator: the dynamic context's configuration must be compatible
        // with the query's (SXXP0004).
        var query = _proc.NewXQueryCompiler().Compile("1").UnderlyingCompiledQuery;
        var other = new Sagain.Query.DynamicQueryContext(new Processor().Implementation);
        var ex = Assert.Throws<Sagain.Trans.XPathException>(() => query.Iterator(other));
        Assert.Equal("SXXP0004", ex.ErrorCodeQName!.LocalPart);
        Assert.NotNull(query.Iterator(new Sagain.Query.DynamicQueryContext(_proc.Implementation)).Next());
    }

    [Fact]
    public void TheCurrentDateAndTimeAreKnownWithoutAController()
    {
        // Java DateTimeValue.getCurrentDateTime: with no controller, as when an expression is
        // evaluated at compile time, the functions take the time now.
        var context = new Sagain.Expr.EarlyEvaluationContext(_proc.Implementation);
        Assert.IsType<Sagain.Value.DateValue>(new Sagain.Functions.DynamicContextAccessor.CurrentDate().Evaluate(context));
        Assert.IsType<Sagain.Value.TimeValue>(new Sagain.Functions.DynamicContextAccessor.CurrentTime().Evaluate(context));
        Assert.IsType<Sagain.Value.DateTimeValue>(new Sagain.Functions.DynamicContextAccessor.CurrentDateTime().Evaluate(context));
        Assert.IsType<Sagain.Value.DayTimeDurationValue>(new Sagain.Functions.DynamicContextAccessor.ImplicitTimezone().Evaluate(context));
    }

    [Fact]
    public void AStaticContextWarningGoesToTheConfigurationsErrorReporter()
    {
        // Java AbstractStaticContext.setConfiguration: the default warning handler reports a
        // warning to a new error reporter from the configuration.
        var reported = new List<IXmlProcessingError>();
        var config = new Configuration { ErrorReporterFactory = _ => new ListReporter(reported) };
        var env = new Sagain.Sxpath.IndependentContext(config);
        env.IssueWarning("Something odd", "SXWN9000", null);
        var warning = Assert.Single(reported);
        Assert.True(warning.IsWarning);
        Assert.Equal("Something odd", warning.Message);
        Assert.Equal("SXWN9000", warning.ErrorCode!.LocalPart);
    }

    [Fact]
    public void ASecondaryResultFallsBackWhenThePrincipalDestinationRefuses()
    {
        // Java PrincipalOutputGatekeeper.makeReceiver: a SaxonApiException from the principal
        // destination gives null, so xsl:result-document uses the result document resolver.
        var controller = new Sagain.Trans.XsltController(_proc.Implementation, null)
        {
            PrincipalDestination = (_, _) => throw new SaxonApiException("refused"),
        };
        var gatekeeper = new Sagain.Serialize.PrincipalOutputGatekeeper(controller, new Sagain.Event.Sink(controller.MakePipelineConfiguration()));
        Assert.Null(gatekeeper.MakeReceiver(new Sagain.Serialize.SerializationProperties()));
    }

    [Fact]
    public void AnAtomizerPassesFnErrorThroughUnchanged()
    {
        // Java Atomizer.iterate: fn:error's exception (and xsl:message's termination) isn't
        // rewritten with the atomizer's role, so it keeps its type, message and error object.
        var call = _proc.NewXPathCompiler().Compile("error(xs:QName('my'), 'boom', 42)").UnderlyingExpression.InternalExpression;
        var atomizer = new Atomizer(call, () => new RoleDiagnostic(RoleDiagnostic.Function, "f", 0));
        var context = new EarlyEvaluationContext(_proc.Implementation);
        foreach (var run in new Action[] { () => atomizer.Iterate(context), () => atomizer.MakeElaborator().ElaborateForPull()(context) })
        {
            var ex = Assert.IsType<Sagain.Functions.Error.UserDefinedXPathException>(Assert.ThrowsAny<Sagain.Trans.XPathException>(run));
            Assert.Equal("boom", ex.Message);
        }
    }

    [Fact]
    public void FactoringOutTheContextItemCanUseAGlobalVariable()
    {
        // Java Optimizer.makeReference: a global variable gets a GlobalVariableReference.
        var exp = _proc.NewXPathCompiler().Compile("string(.)").UnderlyingExpression.InternalExpression;
        var gv = new Sagain.Expr.Instruct.GlobalVariable { VariableQName = new StructuredQName("", NamespaceUri.Null, "g") };
        Assert.True(Sagain.Expr.Parser.Optimizer.FactorOutDot(exp, gv));
        Assert.Contains(exp.Operands(), o => o.ChildExpression is GlobalVariableReference);
    }

    [Fact]
    public void AnXPathContextDocumentIsWhatDocGivesForItsUri()
    {
        // Java XPathDynamicContext.setContextItem: a document with a system ID is put in the
        // document pool, so doc() on that URI gives the same node instead of reading the file.
        var builder = _proc.NewDocumentBuilder();
        builder.BaseUri = new Uri("file:///nowhere/in.xml");
        var doc = builder.Build(new StringReader("<a/>"));
        var selector = _proc.NewXPathCompiler().Compile("doc('file:///nowhere/in.xml') is .").Load();
        selector.ContextItem = doc;
        Assert.True(((XdmAtomicValue)selector.EvaluateSingle()!).AsBoolean());
    }

    [Fact]
    public void AnXPathExpressionCanRunWithinAnExistingController()
    {
        // Java XPathExpression.createDynamicContext(Controller, Item): the dynamic context shares
        // the controller, so it sees the documents in the controller's document pool.
        var config = _proc.Implementation;
        var doc = _proc.NewDocumentBuilder().Build(new StringReader("<a/>"));
        var controller = new Controller(config, null);
        controller.DocumentPool.Add(((INodeInfo)doc.UnderlyingValue).TreeInfo, "file:///pooled.xml");
        var expr = new XPathEvaluator(config).CreateExpression("doc('file:///pooled.xml')/a");
        var result = expr.EvaluateSingle(expr.CreateDynamicContext(controller, null));
        Assert.Equal("a", Assert.IsAssignableFrom<INodeInfo>(result).LocalPart);
    }

    [Fact]
    public void AQueryPrologGoesOnAfterAReportedError()
    {
        // Java XQueryParser.parseProlog: an error that has already been reported (here
        // XQST0033 from declarePrologNamespace, through reportError) is recovered from by
        // skipping to the next semicolon, so later declarations are checked and their errors
        // reported too. The Java reference reports both errors. The query then fails with the
        // first error's code (the port throws the first error itself: ARCHITECTURE.md).
        var reported = new List<Error>();
        var compiler = _proc.NewXQueryCompiler();
        compiler.ErrorReporter = reported.Add;
        var ex = Assert.ThrowsAny<SaxonApiException>(() => compiler.Compile(
            "declare namespace a='x'; declare namespace a='y'; declare namespace b='u'; declare namespace b='v'; 1"));
        Assert.Equal(["XQST0033", "XQST0033"], reported.Select(e => e.ErrorCode!.LocalName));
        Assert.Contains("\"b\"", reported[1].Message, StringComparison.Ordinal);
        Assert.Equal("XQST0033", ex.ErrorCode!.LocalName);
    }

    [Fact]
    public void AGlobalParameterNodeMustComeFromACompatibleConfiguration()
    {
        // Java Controller.getConvertedParameter: a node built with another configuration gives
        // SXXP0004, as the Java reference does for this query.
        var doc = new Processor().NewDocumentBuilder().Build(new StringReader("<a/>"));
        var evaluator = _proc.NewXQueryCompiler().Compile("declare variable $x external; count($x)").Load();
        evaluator.SetExternalVariable(new QName("x"), doc);
        var ex = Assert.ThrowsAny<SaxonApiException>(() => evaluator.Evaluate());
        Assert.Equal("SXXP0004", ex.ErrorCode!.LocalName);
    }

    [Fact]
    public void AReferenceToAStaticParameterIsReplacedByItsValue()
    {
        // Java VariableReference.optimize: a reference to a static global parameter whose select
        // is a literal becomes the literal. The Java reference logs the same optimizer trace
        // for this stylesheet.
        var proc = new Processor();
        var log = new StringWriter();
        proc.Implementation.Logger = new StandardLogger(log);
        proc.Implementation.SetConfigurationProperty(Sagain.Lib.Feature.TraceOptimizerDecisions, true);
        var exec = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:param name='p' static='yes' select=\"'abc'\"/>" +
            "<xsl:template name='xsl:initial-template'><xsl:value-of select='$p'/></xsl:template></xsl:stylesheet>"), null));
        Assert.Contains("Replaced static parameter p by its value", log.ToString(), StringComparison.Ordinal);
        var writer = new StringWriter();
        var serializer = proc.NewSerializer(writer);
        serializer.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        exec.Load30().CallTemplate(null, serializer);
        Assert.Equal("abc", writer.ToString());
    }

    [Fact]
    public void AContextForAStylesheetHasAnXsltController()
    {
        // Java XPathContextMajor(Item, Executable): a PreparedStylesheet gets an XsltController.
        var pss = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'/>"), null))
            .UnderlyingCompiledStylesheet;
        Assert.IsType<Sagain.Trans.XsltController>(new XPathContextMajor(null, pss).Controller);
        var xpathExec = new Sagain.Expr.Instruct.Executable(_proc.Implementation);
        Assert.IsType<Controller>(new XPathContextMajor(null, xpathExec).Controller);
    }

    [Theory]
    [InlineData("for $i in 1 to 3 let $x := $i return $x", "i True,x False")]
    [InlineData("for $i in 1 to 3 let $x := $i where $x gt 1 return $i", "i True,x False,i True")]
    public void AFlworVariableIsLoopingOnlyIfALoopingClauseComesBeforeItsUse(string query, string expected)
    {
        // Java ExpressionTool.isLoopingReference: for a variable bound in a FLWOR expression,
        // FLWORExpression.hasLoopingVariableReference decides. The expected answers are the
        // Java reference's for the same unoptimized queries.
        var proc = new Processor();
        proc.Implementation.SetConfigurationProperty(Sagain.Lib.Feature.OptimizationLevel, "0");
        var exp = proc.NewXQueryCompiler().Compile(query).UnderlyingCompiledQuery.Expression;
        var found = new List<string>();
        void Walk(Expression e)
        {
            if (e is VariableReference { Binding: { } b } vr)
            {
                found.Add(vr.DisplayName + " " + ExpressionTool.IsLoopingReference(vr, b));
            }
            foreach (var o in e.Operands())
            {
                Walk(o.ChildExpression);
            }
        }
        Walk(exp);
        Assert.Equal(expected, string.Join(",", found));
    }

    [Fact]
    public void AnEvaluatedClosureIsDepictedByItsValue()
    {
        // Java Err.depictSequence: a SingletonClosure or MemoClosure is described by its value
        // once it has been evaluated, and as not yet evaluated before that.
        var context = new XPathContextMajor(null, new Executable(_proc.Implementation));
        var many = _proc.NewXPathCompiler().Compile("1 to 3").UnderlyingExpression.InternalExpression;
        var memo = new MemoClosure(many, many.MakeElaborator().ElaborateForPull(), context);
        Assert.Equal("(*not-yet-evaluated sequence*)", Sagain.Trans.Err.DepictSequence(memo));
        var all = memo.Reduce();
        Assert.Equal(Sagain.Trans.Err.DepictSequence(all), Sagain.Trans.Err.DepictSequence(memo));
        var one = _proc.NewXPathCompiler().Compile("42").UnderlyingExpression.InternalExpression;
        var single = new SingletonClosure(one, one.MakeElaborator().ElaborateForPull(), context);
        Assert.Equal("(*not-yet-evaluated singleton*)", Sagain.Trans.Err.DepictSequence(single));
        var item = single.AsItem()!;
        Assert.Equal(Sagain.Trans.Err.Depict(item), Sagain.Trans.Err.DepictSequence(single));
    }

    [Fact]
    public void AllocatingSlotsGivesALocalParamWithoutOneTheNextSlot()
    {
        // Java ExpressionTool.allocateSlots: a LocalParam whose slot number is still negative
        // takes the next free slot.
        var param = new LocalParam();
        Assert.Equal(6, ExpressionTool.AllocateSlots(param, 5, null));
        Assert.Equal(5, param.SlotNumber);
        Assert.Equal(6, ExpressionTool.AllocateSlots(param, 6, null));
        Assert.Equal(5, param.SlotNumber);
    }

    [Fact]
    public void WithTimingASecondaryResultLogsWhereItIsWritten()
    {
        // Java ResultDocument.processLeft calls traceDestination, which, with timing on, logs
        // "Writing to" and the destination's system ID.
        var config = new Configuration { IsTiming = true };
        var log = new StringWriter();
        config.Logger = new StandardLogger(log);
        var pss = Sagain.Style.Compilation.CompileSingletonPackage(config, new Sagain.Trans.CompilerInfo(config),
            new StreamSource(new StringReader(
                "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
                "<xsl:template name='xsl:initial-template'><xsl:result-document href='second.xml'><a/></xsl:result-document></xsl:template>" +
                "</xsl:stylesheet>"), "file:///t/s.xsl"));
        var controller = pss.NewController();
        controller.InitializeController(new GlobalParameterSet());
        controller.BaseOutputUri = "file:/out/principal.xml";
        controller.ResultDocumentResolver = new SinkResolver();
        var output = new Sagain.Event.Sink(controller.MakePipelineConfiguration());
        controller.CallTemplate(new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"), output);
        Assert.Contains("Writing to file:/out/second.xml", log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SerializingASourceUsesTheConfigurationsParseOptions()
    {
        // Java Serializer.serialize(Source) and serializeToString(Source) send the source with
        // the configuration's parse options, so its whitespace stripping applies. The Java
        // reference gives "<a><b/></a>" for this.
        var proc = new Processor();
        proc.Implementation.SetConfigurationProperty(Sagain.Lib.Feature.StripWhitespace, "all");
        var sw = new StringWriter();
        var serializer = proc.NewSerializer(sw);
        serializer.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        serializer.Serialize(new StreamSource(new StringReader("<a> <b/> </a>"), null));
        Assert.Equal("<a><b/></a>", sw.ToString());
        Assert.Equal("<a><b/></a>", serializer.SerializeToString(new StreamSource(new StringReader("<a> <b/> </a>"), null)));
    }

    [Fact]
    public void AWarningOnNoMatchGoesToTheErrorReporter()
    {
        // Java RuleSetWithWarnings.outputWarning reports XTDE0555 as a warning to the
        // controller's error reporter. The Java reference reports the document node and then
        // the element for this.
        var transformer = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:mode warning-on-no-match='yes' on-no-match='shallow-skip'/></xsl:stylesheet>"), null)).Load30();
        var errors = new List<Error>();
        transformer.ErrorReporter = errors.Add;
        transformer.ApplyTemplates(new StreamSource(new StringReader("<a/>"), null));
        Assert.Equal(["No user-defined template rule matches the node /", "No user-defined template rule matches the node /a"],
            errors.Select(e => e.Message));
        Assert.All(errors, e => Assert.True(e.IsWarning && e.ErrorCode?.LocalName == "XTDE0555"));
    }

    [Fact]
    public void AValidationExceptionsFailureKeepsItsLocation()
    {
        // Java ValidationException.getValidationFailure copies the exception's locator.
        var e = new ValidationException("bad");
        e.WithLocation(new Sagain.Expr.Parser.Loc("file:///x.xml", 3, 4));
        var failure = e.ValidationFailure;
        Assert.Equal("file:///x.xml", failure.SystemId);
        Assert.Equal(3, failure.LineNumber);
        Assert.Equal(4, failure.ColumnNumber);
    }

    [Fact]
    public void TheErrorTypesAlphaCodeIsX()
    {
        // Java ErrorType.getBasicAlphaCode.
        Assert.Equal("X", ErrorType.Instance.BasicAlphaCode);
    }

    [Fact]
    public void ALiteralFunctionItemMakesAFunctionLiteral()
    {
        // Java Literal.makeLiteral: a function item that isn't a map or an array gives a
        // FunctionLiteral; a map gives a plain Literal.
        var compiler = _proc.NewXPathCompiler();
        var fn = (IFunctionItem)compiler.EvaluateSingle("abs#1", null)!.UnderlyingValue;
        var literal = Assert.IsType<Sagain.Functions.Hof.FunctionLiteral>(Literal.MakeLiteral(fn));
        Assert.Equal(fn.FunctionItemType, literal.ItemType);
        var map = (IGroundedValue)compiler.EvaluateSingle("map{1:2}", null)!.UnderlyingValue;
        Assert.IsType<Literal>(Literal.MakeLiteral(map));
    }

    [Fact]
    public void AnXsltFunctionComputingAtomicValuesWithValueOfGivesAWarning()
    {
        // Java UserFunction.typeCheck warns (SXWN9032) when a function body is xsl:value-of
        // and the declared result type is atomic but not xs:string. The Java reference gives
        // the same warning for this stylesheet.
        var compiler = _proc.NewXsltCompiler();
        var errors = new List<Error>();
        compiler.ErrorReporter = errors.Add;
        compiler.Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:f='f' xmlns:xs='http://www.w3.org/2001/XMLSchema'>" +
            "<xsl:function name='f:f' as='xs:integer'><xsl:value-of select='1'/></xsl:function>" +
            "<xsl:function name='f:g' as='xs:string'><xsl:value-of select='1'/></xsl:function>" +
            "<xsl:template name='xsl:initial-template'><xsl:sequence select='f:f(), f:g()'/></xsl:template>" +
            "</xsl:stylesheet>"), null));
        var warning = Assert.Single(errors);
        Assert.True(warning.IsWarning);
        Assert.Equal("SXWN9032", warning.ErrorCode?.LocalName);
    }

    [Fact]
    public void AnXsltTransformersReceiverTakesTheCallersPipelineConfiguration()
    {
        // Java XsltTransformer.getReceiver sets the given pipeline configuration on the
        // receiver it returns.
        var transformer = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'/>"), null)).Load();
        transformer.Destination = new XdmDestination();
        var pipe = _proc.Implementation.MakePipelineConfiguration();
        var receiver = transformer.GetReceiver(pipe, new Sagain.Serialize.SerializationProperties());
        Assert.Same(pipe, receiver.PipelineConfiguration);
    }

    [Fact]
    public void TwoRecordTypesHaveMapAsTheirCommonSuperType()
    {
        // Java Type.getCommonSuperType: record types have a null primitive type, so two of them
        // share one, and two map types give map(*) (the Java reference gives "map(*)").
        Assert.Same(Sagain.Ma.Map.MapType.AnyMapType,
            SaxonType.GetCommonSuperType(Sagain.Ma.Map.RecordType.ValueRecord, Sagain.Ma.Map.RecordType.KeyValueRecord));
    }

    [Fact]
    public void ResettingAStaticQueryContextClearsItsModuleResolverAndErrorReporter()
    {
        // Java StaticQueryContext.reset sets the module URI resolver to null and the error
        // reporter back to the default (the Java reference gives null for the resolver).
        var context = new Sagain.Query.StaticQueryContext(_proc.Implementation)
        {
            ModuleUriResolver = new StandardModuleUriResolver(),
            ErrorReporter = new ListReporter([]),
        };
        context.Reset();
        Assert.Null(context.ModuleUriResolver);
        Assert.Null(context.ErrorReporter);
    }

    [Fact]
    public void TheNumericUTypeGivesXsNumericAsItsItemType()
    {
        // Java UType.toItemType gives NumericType for the union of double, float and decimal
        // (the Java reference gives xs:numeric), not a choice of the three.
        Assert.Same(NumericType.Instance, UType.Numeric.ToItemType());
    }

    [Fact]
    public void CopyingAStaticQueryContextKeepsItsModuleResolver()
    {
        // Java StaticQueryContext.copyFrom copies the module URI resolver with the other settings.
        var resolver = new StandardModuleUriResolver();
        var original = new Sagain.Query.StaticQueryContext(_proc.Implementation) { ModuleUriResolver = resolver };
        var copy = new Sagain.Query.StaticQueryContext(_proc.Implementation);
        copy.CopyFrom(original);
        Assert.Same(resolver, copy.ModuleUriResolver);
    }

    private const string RequiredParamStylesheet =
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
        "<xsl:param name='p' required='yes'/>" +
        "<xsl:template name='xsl:initial-template'><a/></xsl:template></xsl:stylesheet>";

    [Fact]
    public void AMissingRequiredParameterGoesToTheErrorReporter()
    {
        // Java Controller.initializeController reports a parameter error to the controller's
        // error reporter before throwing it. The Java reference reports XTDE0050 once and
        // throws it from Xslt30Transformer.callTemplate.
        var transformer = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(RequiredParamStylesheet), null)).Load30();
        var errors = new List<Error>();
        transformer.ErrorReporter = errors.Add;
        var e = Assert.Throws<SaxonApiException>(() => transformer.CallTemplate(null, new XdmDestination()));
        Assert.Equal("XTDE0050", e.ErrorCode?.LocalName);
        Assert.Equal(["XTDE0050"], errors.Select(r => r.ErrorCode?.LocalName));
    }

    [Fact]
    public void AnXsltTransformerReportsAMissingRequiredParameterOnce()
    {
        // Java bug 124 (SAXON-BUGS.md): Controller.initializeController reports the error
        // without marking it reported, so XsltTransformer.transform reports it again (the Java
        // reference reports XTDE0050 twice). The port reports it once.
        var transformer = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(RequiredParamStylesheet), null)).Load();
        var errors = new List<Error>();
        transformer.ErrorReporter = errors.Add;
        transformer.InitialTemplate = new QName("http://www.w3.org/1999/XSL/Transform", "initial-template");
        transformer.Destination = new XdmDestination();
        var e = Assert.Throws<SaxonApiException>(transformer.Transform);
        Assert.Equal("XTDE0050", e.ErrorCode?.LocalName);
        Assert.Equal(["XTDE0050"], errors.Select(r => r.ErrorCode?.LocalName));
    }

    private sealed class SinkResolver : Sagain.Lib.IResultDocumentResolver
    {
        public Sagain.Event.IReceiver Resolve(IXPathContext context, string href, string? baseUri,
            Sagain.Serialize.SerializationProperties properties) =>
            new Sagain.Event.Sink(context.Controller!.MakePipelineConfiguration())
            {
                SystemId = Sagain.Lib.StandardResultDocumentResolver.ResolveUri(href, baseUri),
            };
    }

    [Fact]
    public void AFunctionItemLiteralHasTheFunctionUType()
    {
        // Java Literal.getStaticUType gives UType.FUNCTION for a function item (a map here),
        // where Expression.getStaticUType would give UType.ANY.
        var literal = Literal.MakeLiteral(Sagain.Ma.Map.EmptyMap.GetInstance(31));
        Assert.Equal(UType.Function, literal.GetStaticUType(UType.Any));
    }

    [Fact]
    public void ADisabledFunctionIsNotAvailableToFunctionLookup()
    {
        // Java FunctionLookup.lookup gives null for a function disabled in the configuration.
        // The Java reference gives false for upper-case and true for lower-case.
        var proc = new Processor();
        proc.Implementation.DisableFunction(new StructuredQName("", NamespaceUri.Fn, "upper-case"));
        var xc = proc.NewXPathCompiler();
        Assert.Equal("false", xc.Evaluate(
            "exists(function-lookup(QName('http://www.w3.org/2005/xpath-functions', 'upper-case'), 1))", null).ToString());
        Assert.Equal("true", xc.Evaluate(
            "exists(function-lookup(QName('http://www.w3.org/2005/xpath-functions', 'lower-case'), 1))", null).ToString());
    }

    [Fact]
    public void ADisabledFunctionIsNotAvailableToFunctionAvailable()
    {
        // Java FunctionAvailable.makeOptimizedFunctionCall (literal arguments) and
        // isFunctionAvailable (computed ones) give false for a function disabled in the
        // configuration. The Java reference gives <r s="false" d="false" d1="false" l="true"/>.
        var proc = new Processor();
        proc.Implementation.DisableFunction(new StructuredQName("", NamespaceUri.Fn, "upper-case"));
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:output omit-xml-declaration='yes'/><xsl:param name='n' select=\"'upper-case'\"/>"
                  + "<xsl:template name='xsl:initial-template'><r s=\"{function-available('upper-case')}\""
                  + " d=\"{function-available($n)}\" d1=\"{function-available($n, 1)}\""
                  + " l=\"{function-available(concat('lower-', 'case'))}\"/></xsl:template></xsl:stylesheet>";
        var result = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30().CallTemplate(null);
        Assert.Equal("<r s=\"false\" d=\"false\" d1=\"false\" l=\"true\"/>", result.ToString());
    }

    [Fact]
    public void AnArrayConstructorAfterASlashGivesAWarning()
    {
        // Java SlashExpression.typeCheck warns (SXWN9028) when the step after '/' is a square
        // array constructor with one member. The Java reference warns for the first expression
        // only.
        var ev = new XPathEvaluator(new Configuration());
        var warnings = new List<string?>();
        ev.StaticContext.WarningHandler = (message, code, location) => warnings.Add(code);
        ev.CreateExpression("//x/[@a]");
        ev.CreateExpression("//x/[@a, @b]");
        ev.CreateExpression("//x/*[@a]");
        Assert.Equal(["SXWN9028"], warnings);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheXsltControllerReportsADynamicErrorOnce(bool callTemplate)
    {
        // Java XsltController.callTemplate and applyTemplates catch an XPathException and call
        // handleXPathException, which reports it to the error reporter (once) and rethrows it.
        var config = new Configuration();
        var pss = Sagain.Style.Compilation.CompileSingletonPackage(config, new Sagain.Trans.CompilerInfo(config),
            new StreamSource(new StringReader(
                "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
                "<xsl:template name='xsl:initial-template' match='.'><xsl:sequence select=\"error(QName('', 'MINE'), 'boom')\"/></xsl:template>" +
                "</xsl:stylesheet>"), "file:///t/s.xsl"));
        var controller = pss.NewController();
        var reported = new List<IXmlProcessingError>();
        controller.ErrorReporter = new ListReporter(reported);
        controller.InitializeController(new GlobalParameterSet());
        var output = new Sagain.Event.Sink(controller.MakePipelineConfiguration());
        var e = Assert.ThrowsAny<Sagain.Trans.XPathException>(() =>
        {
            if (callTemplate)
            {
                controller.CallTemplate(new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"), output);
            }
            else
            {
                controller.ApplyTemplates(StringValue.MakeStringValue("x"), output);
            }
        });
        Assert.True(e.HasBeenReported);
        var error = Assert.Single(reported);
        Assert.Equal("MINE", error.ErrorCode!.LocalPart);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACopiedNodeTakesTheSystemIdOfTheLocationCopier(bool linked)
    {
        // Java TinyBuilder.open and LinkedTreeBuilder.open take the system ID from the
        // LocationCopier that Sender.sendDocumentInfo leaves in the pipeline. The Java reference
        // gives http://b/y.xml for the document, not the builder's own system ID, and keeps
        // http://a/x.xml for the element.
        var doc = _proc.NewDocumentBuilder().Build(new StreamSource(new StringReader("<a><b/></a>"), "http://a/x.xml"));
        var pipe = _proc.Implementation.MakePipelineConfiguration();
        Sagain.Event.Builder builder = linked ? new Sagain.Tree.Linked.LinkedTreeBuilder(pipe) : new Sagain.Tree.Tiny.TinyBuilder(pipe);
        builder.SystemId = "http://c/z.xml";
        Sagain.Event.Sender.SendDocumentInfo(doc.UnderlyingNode, builder, new Loc("http://b/y.xml", -1, -1));
        var root = builder.CurrentRoot!;
        Assert.Equal("http://b/y.xml", root.SystemId);
        Assert.Equal("http://a/x.xml", root.Children().First().SystemId);
    }

    [Fact]
    public void AFilterOnLastGivesAtMostOneItem()
    {
        // Java FilterExpression.computeCardinality: a filter that is IsLastExpression(true)
        // gives zero or one item, as in the Java reference; IsLastExpression(false) doesn't.
        var seq = new SequenceExtent<IItem>([Int64Value.MakeIntegerValue(1), Int64Value.MakeIntegerValue(2)]);
        Assert.Equal(StaticProperty.AllowsZeroOrOne,
            new FilterExpression(Literal.MakeLiteral(seq), new IsLastExpression(true)).Cardinality);
        Assert.Equal(StaticProperty.AllowsZeroOrMore,
            new FilterExpression(Literal.MakeLiteral(seq), new IsLastExpression(false)).Cardinality);
    }

    [Theory]
    [InlineData("string(attribute x {'a'})", true)]
    [InlineData("string(comment{'a'})", true)]
    [InlineData("string(text{'a'})", false)]
    public void TheStringOfASimpleNodeConstructorIsItsContent(string query, bool folded)
    {
        // Java String_1.makeOptimizedFunctionCall replaces string() of a simple node
        // constructor that gives exactly one node with the constructor's select expression. The
        // Java reference compiles the first two to the string literal "a", and keeps fn:string
        // for the text node constructor, which can give no node.
        var exp = new Sagain.Query.StaticQueryContext(_proc.Implementation).CompileQuery(query);
        Assert.Equal(folded, exp.Expression is StringLiteral lit && lit.StringValue.ToString() == "a");
    }

    [Fact]
    public void AWarningWithATerminationMessageStopsTheTransformation()
    {
        // Java Controller.warning throws when the error reporter gives the warning a termination
        // message. The Java reference reports the pattern's FORG0001 warning, then fails with
        // "Error reporter promoted warning to fatal error: stop" (FORG0001), reported as an error.
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xs='http://www.w3.org/2001/XMLSchema'>"
                  + "<xsl:template match='*[xs:integer(@a) = 1]'>one</xsl:template>"
                  + "<xsl:template match='/'><xsl:apply-templates select='*'/></xsl:template></xsl:stylesheet>";
        var tr = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        var doc = _proc.NewDocumentBuilder().Build(new StreamSource(new StringReader("<r a='x'/>"), null));
        var reported = new List<string>();
        tr.ErrorReporter = err =>
        {
            reported.Add((err.IsWarning ? "warning " : "error ") + err.ErrorCode?.LocalName);
            if (err.IsWarning)
            {
                err.TerminationMessage = "stop";
            }
        };
        var e = Assert.Throws<SaxonApiException>(() => tr.ApplyTemplates(doc));
        Assert.Equal("Error reporter promoted warning to fatal error: stop", e.Message);
        Assert.Equal(["warning FORG0001", "error FORG0001"], reported);
    }

    [Theory]
    [InlineData(true, "Cannot atomize a map ({})")]
    [InlineData(false, "Cannot atomize a function item")]
    public void ASingletonAtomizerOfAMapOrFunctionGivesFoty0013(bool map, string message)
    {
        // Java SingletonAtomizer.typeCheck gives FOTY0013 with these messages for a map or a
        // function item, as in the Java reference, rather than XPTY0004.
        var config = new Configuration();
        var env = new IndependentContext(config);
        var operand = map
            ? Literal.MakeLiteral(Sagain.Ma.Map.EmptyMap.GetInstance(31))
            : new XPathEvaluator(config).CreateExpression("function(){1}").InternalExpression;
        operand.SetRetainedStaticContext(env.MakeRetainedStaticContext());
        var atomizer = new SingletonAtomizer(operand, () => new RoleDiagnostic(RoleDiagnostic.Function, "f", 0), true);
        atomizer.SetRetainedStaticContext(env.MakeRetainedStaticContext());
        var e = Assert.Throws<Sagain.Trans.XPathException>(() =>
            atomizer.TypeCheck(ExpressionVisitor.Make(env), config.DefaultContextItemStaticInfo));
        Assert.Equal("FOTY0013", e.ErrorCodeQName?.LocalPart);
        Assert.Equal(message, e.Message);
    }

    [Theory]
    [InlineData("Q{x}f()", true, "Cannot find a 0-argument function named Q{x}f()")]
    [InlineData("Q{x}f()", false, "Cannot find a 0-argument function named Q{x}f(). External function calls have been disabled")]
    [InlineData("string(1,2,3,4,5,6,7)", true, "Cannot find a 7-argument function named Q{http://www.w3.org/2005/xpath-functions}string(). The namespace URI and local name are recognized, but the number of arguments is wrong")]
    [InlineData("string(1,2,3,4,5,6,7)", false, "Cannot find a 7-argument function named Q{http://www.w3.org/2005/xpath-functions}string(). External function calls have been disabled")]
    public void AMissingFunctionSaysWhenExternalFunctionsAreDisabled(string xpath, bool allow, string message)
    {
        // Java XPathParser.reportMissingFunction says "External function calls have been
        // disabled" instead of the other explanations when ALLOW_EXTERNAL_FUNCTIONS is off. The
        // messages are the Java reference's.
        var config = new Configuration { AllowExternalFunctions = allow };
        var e = Assert.ThrowsAny<Sagain.Trans.XPathException>(() => new XPathEvaluator(config).CreateExpression(xpath));
        Assert.Equal(message, e.Message);
    }

    [Theory]
    [InlineData("[1, 2]", "xs:integer")]
    [InlineData("abs#1", "xs:error")]
    [InlineData("map{1:2}", "xs:error")]
    [InlineData("[abs#1]", "xs:anyAtomicType")]
    [InlineData("1", "xs:integer")]
    public void TheAtomizedTypeOfAnArrayIsItsMembersAndOfAFunctionIsAnError(string xpath, string expected)
    {
        // Java Atomizer.getAtomizedItemType: an array type gives its member type's atomized type,
        // and any other function item type (a map included) gives xs:error. The types are the
        // Java reference's.
        var exp = _proc.NewXPathCompiler().Compile(xpath).UnderlyingExpression.InternalExpression;
        Assert.Equal(expected, Atomizer.GetAtomizedItemType(exp, false).ToString());
    }

    [Fact]
    public void AValidationFailuresExceptionHasTheFailuresLocation()
    {
        // Java ValidationException(ValidationFailure) passes the failure as the exception's
        // location, and ValidationFailure.makeException sets a location the kept exception
        // doesn't have yet. The results are the Java reference's.
        var vf = new ValidationFailure("bad");
        vf.SetLocator(new Loc("file:/x.xsl", 5, 3));
        var e = vf.MakeException();
        Assert.Equal("file:/x.xsl", e.Location!.SystemId);
        Assert.Equal(5, e.Location.LineNumber);
        Assert.Equal(3, e.Location.ColumnNumber);
        Assert.Equal("FORG0001", e.ErrorCodeQName!.LocalPart);

        var vf2 = new ValidationFailure("bad");
        var e2 = vf2.MakeException();
        Assert.Equal(-1, e2.Location!.LineNumber);
        vf2.SetLocator(new Loc("file:/y.xsl", 7, 2));
        var e3 = vf2.MakeException();
        Assert.Same(e2, e3);
        Assert.Equal("file:/y.xsl", e3.Location!.SystemId);
        Assert.Equal(7, e3.Location.LineNumber);
    }

    [Theory]
    [InlineData("upper-case('a')")]
    [InlineData("upper-case#1('b')")]
    public void ADisabledFunctionCantBeCalledOrReferenced(string expression)
    {
        // Java XPathParser.parseFunctionCall and parseNamedFunctionReference, and in XQuery
        // DraftFunctionCall.simplify and DraftFunctionReference.simplify, report a function
        // disabled in the configuration as XPST0017. The message is the Java reference's.
        var proc = new Processor();
        proc.Implementation.DisableFunction(new StructuredQName("", NamespaceUri.Fn, "upper-case"));
        const string message = "Function Q{http://www.w3.org/2005/xpath-functions}upper-case has been disabled in this Saxon Configuration";
        var xpath = Assert.ThrowsAny<SaxonApiException>(() => proc.NewXPathCompiler().Evaluate(expression, null));
        Assert.Equal("XPST0017", xpath.ErrorCode!.LocalName);
        Assert.Equal(message, xpath.Message);
        var xquery = Assert.ThrowsAny<SaxonApiException>(() => proc.NewXQueryCompiler().Compile(expression).Load().Evaluate());
        Assert.Equal("XPST0017", xquery.ErrorCode!.LocalName);
        Assert.Equal(message, xquery.Message);
        Assert.Equal("a", proc.NewXPathCompiler().Evaluate("lower-case('A')", null).ToString());
    }

    [Fact]
    public void ABlocksItemTypeLeavesOutMessages()
    {
        // Java Block.getItemType leaves out xsl:message instructions, whose item type is item().
        // The types are the Java reference's.
        var rsc = new IndependentContext(new Configuration()).MakeRetainedStaticContext();
        var withValue = new Block([new MessageInstr(new StringLiteral("hi"), new StringLiteral("no"), null),
            Literal.MakeLiteral(Int64Value.MakeIntegerValue(1))]);
        withValue.SetRetainedStaticContext(rsc);
        Assert.Equal("xs:integer", withValue.ItemType.ToString());
        var onlyMessage = new Block([new MessageInstr(new StringLiteral("hi"), new StringLiteral("no"), null)]);
        onlyMessage.SetRetainedStaticContext(rsc);
        Assert.Equal("xs:error", onlyMessage.ItemType.ToString());
    }

    [Theory]
    [InlineData("3.0", "", "XTSE1520", "There is no type named f:t in an imported schema")]
    [InlineData("4.0", " schema-role='x'", "XTSE4045", "There is no imported schema with role 'x'")]
    public void ATypeAttributeNamingAnUnknownTypeIsReported(string version, string role, string code, string message)
    {
        // Java StyleElement.getSchemaType: the default schema role has Saxon-HE's empty schema,
        // so a type that isn't built in is XTSE1520; a role with no schema is XTSE4045 (where the
        // Java then fails with a NullPointerException, SAXON-BUGS.md 125). The errors are the
        // Java reference's.
        var compiler = _proc.NewXsltCompiler();
        var errors = new List<Error>();
        compiler.ErrorReporter = errors.Add;
        Assert.ThrowsAny<SaxonApiException>(() => compiler.Compile(new StreamSource(new StringReader(
            $"<xsl:stylesheet version='{version}' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:f='urn:f'>" +
            $"<xsl:template name='xsl:initial-template'><xsl:element name='a' type='f:t'{role}/></xsl:template>" +
            "</xsl:stylesheet>"), null)));
        Assert.Equal(["XTSE1660", code], errors.Select(e => e.ErrorCode?.LocalName));
        Assert.Equal(message, errors[1].Message);
    }

    [Fact]
    public void AnXsltControllerMustBeInitializedBeforeItRuns()
    {
        // Java Controller.checkReadiness throws IllegalStateException when initializeController
        // hasn't been called (no binderies yet).
        var config = new Configuration();
        var pss = Sagain.Style.Compilation.CompileSingletonPackage(config, new Sagain.Trans.CompilerInfo(config),
            new StreamSource(new StringReader(
                "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
                "<xsl:template name='xsl:initial-template'><a/></xsl:template>" +
                "</xsl:stylesheet>"), "file:///t/s.xsl"));
        var controller = pss.NewController();
        var output = new Sagain.Event.Sink(controller.MakePipelineConfiguration());
        var name = new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template");
        var e = Assert.Throws<InvalidOperationException>(() => controller.CallTemplate(name, output));
        Assert.Equal("The Controller has not been initialized", e.Message);
        controller.InitializeController(new GlobalParameterSet());
        controller.CallTemplate(name, output);
    }

    [Fact]
    public void SimplifyingTheAtomizationOfAValueOfMakesACast()
    {
        // Java Atomizer.simplify replaces data(xsl:value-of) by the value-of's cast to
        // xs:untypedAtomic (ValueOf.convertToCastAsString), unless output escaping is disabled.
        var rsc = new IndependentContext(new Configuration()).MakeRetainedStaticContext();
        var valueOf = new ValueOf(new StringLiteral("hi"), false, false);
        valueOf.SetRetainedStaticContext(rsc);
        var atomizer = Atomizer.MakeAtomizer(valueOf, null);
        atomizer.SetRetainedStaticContext(rsc);
        var simplified = atomizer.Simplify();
        Assert.IsType<CastExpression>(simplified);
        Assert.Equal("xs:untypedAtomic", simplified.ItemType.ToString());
        var noEscaping = new ValueOf(new StringLiteral("hi"), true, false);
        noEscaping.SetRetainedStaticContext(rsc);
        var kept = Atomizer.MakeAtomizer(noEscaping, null);
        kept.SetRetainedStaticContext(rsc);
        Assert.IsType<Atomizer>(kept.Simplify());
    }

    [Fact]
    public void AnAxisStepWhoseTestOverlapsTheAxisGetsTheirIntersectionAsItsType()
    {
        // Java AxisExpression.checkPlausibility: when the axis's target type overlaps the node test
        // without subsuming it, the step's item type is their intersection (a CombinedNodeTest).
        // The port threw NotSupportedException. The type is the Java reference's.
        var config = new Configuration();
        var env = new IndependentContext(config);
        env.SetOptimizerOptions(new OptimizerOptions("lvmtd")); // with void expressions, which run the check
        var step = new AxisExpression(AxisInfo.Attribute, Sagain.Pattern.MultipleNodeKindTest.DocElemAttr);
        step.SetRetainedStaticContext(env.MakeRetainedStaticContext());
        var checkedStep = step.TypeCheck(ExpressionVisitor.Make(env), config.MakeContextItemStaticInfo(Sagain.Type.GNode.NodeKindType.Element));
        Assert.IsType<AxisExpression>(checkedStep);
        Assert.Equal("attribute()", checkedStep.ItemType.ToString());
    }

    [Fact]
    public void TheFunctionUTypesItemTypeIsAnyFunction()
    {
        // Java UType.toItemType(PrimitiveUType) gives AnyFunctionType for FUNCTION (the port gave
        // item()); EXTENSION gives item(). The types are the Java reference's.
        Assert.Equal("function(*)", UType.ToItemType(PrimitiveUType.Function).ToString());
        Assert.Equal("function(*)", UType.Function.ToItemType().ToString());
        Assert.Equal("item()", UType.ToItemType(PrimitiveUType.Extension).ToString());
    }

    [Fact]
    public void APathThatStartsWithDocKeepsItsFilterOnTheLastStep()
    {
        // Java SlashExpression.optimize: a/b[filter] becomes (a/b)[filter], to help indexing,
        // unless the path starts with doc() or document() (for streaming). The port made the
        // rewrite for doc() paths too. The expression classes are the Java reference's.
        var ev = new XPathEvaluator(new Configuration());
        Assert.IsType<SlashExpression>(ev.CreateExpression("doc('file:///x.xml')/a/b[@c]").InternalExpression);
        Assert.IsType<FilterExpression>(ev.CreateExpression("/a/b[@c]").InternalExpression);
    }

    [Fact]
    public void AVariableReadToTheEndTenTimesIsThenEvaluatedEagerly()
    {
        // Java MemoClosure.makeSequence gives the learning evaluator to its MemoSequence, which
        // reports when it has been read to the end (MemoSequence.ProgressiveIterator.next and
        // close); after ten complete reads the evaluator switches to eager evaluation. The port's
        // MemoSequence didn't report, so evaluation stayed lazy. The Java reference gives nine
        // more MemoClosures and then a grounded value.
        var xe = new XPathEvaluator(new Configuration()).CreateExpression("(1 to 5) ! (. * 2)");
        var e = xe.InternalExpression;
        var ctx = xe.CreateDynamicContext().XPathContextObject;
        var le = Sagain.Expr.Elab.LearningEvaluator.MakeLearningEvaluator(e, e.MakeElaborator().Lazily(true, false));
        for (var i = 0; i < 10; i++)
        {
            var s = le.Evaluate(ctx);
            Assert.IsType<MemoClosure>(s);
            var it = s.Iterate();
            while (it.Next() is not null)
            {
            }
        }
        Assert.IsAssignableFrom<IGroundedValue>(le.Evaluate(ctx));
    }

    [Fact]
    public void AnUndoubledQuantifierInARegexAttributeGetsAWarning()
    {
        // Java AttributeValueTemplate.make warns (SXWN9036) when the regex AVT of
        // xsl:analyze-string has {n} or {n,m}, which was probably meant as a quantifier. The
        // messages are the Java reference's.
        var compiler = _proc.NewXsltCompiler();
        var errors = new List<IXmlProcessingError>();
        compiler.SetErrorList(errors);
        compiler.Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:template name='xsl:initial-template'>" +
            "<xsl:analyze-string select='.' regex='[0-9]{{2}}[0-9]{1}'><xsl:matching-substring/></xsl:analyze-string>" +
            "<xsl:analyze-string select='.' regex='[0-9]{2,3}'><xsl:matching-substring/></xsl:analyze-string>" +
            "<xsl:value-of select='.' separator='{1}'/>" +
            "</xsl:template></xsl:stylesheet>"), null));
        Assert.Equal(
            [
                "Found {1} in regex attribute: perhaps {{1}} was intended? (The attribute is an AVT, so curly braces should be doubled)",
                "Found {2,3} in regex attribute: perhaps {{2,3}} was intended? (The attribute is an AVT, so curly braces should be doubled)",
            ],
            errors.Where(e => e.IsWarning && e.ErrorCode?.LocalPart == "SXWN9036").Select(e => e.Message));
    }

    [Fact]
    public void ASaplingTreeIsBuiltInTheConfigurationsTreeModel()
    {
        // Java SaplingElement.toNodeInfo and SaplingDocument.toNodeInfo build the tree with the
        // tree model of the configuration's parse options; the port always made a tiny tree.
        // The node classes are the Java reference's.
        var config = new Configuration();
        Assert.IsType<Sagain.Tree.Tiny.TinyElementImpl>(Sagain.Sapling.Saplings.Elem("a").ToNodeInfo(config));
        config.DefaultTreeModel = Sagain.Om.TreeModel.LinkedTree;
        Assert.IsType<Sagain.Tree.Linked.ElementImpl>(Sagain.Sapling.Saplings.Elem("a").ToNodeInfo(config));
        Assert.IsType<Sagain.Tree.Linked.DocumentImpl>(
            Sagain.Sapling.Saplings.Doc().WithChild(Sagain.Sapling.Saplings.Elem("a")).ToNodeInfo(config));
    }

    [Fact]
    public void AKeyWithACollationThatCantMakeKeysIsAStaticError()
    {
        // Java XSLKey.compileDeclaration reports XTSE1210 when the key's collation can't produce
        // collation keys (Platform.canReturnCollationKeys: a declared comparator that isn't a
        // Collator). The port compiled the key and failed only when it was used. The error is
        // the Java reference's.
        var proc = new Processor();
        proc.DeclareCollation("http://x/c", StringComparer.OrdinalIgnoreCase);
        var compiler = proc.NewXsltCompiler();
        var errors = new List<IXmlProcessingError>();
        compiler.SetErrorList(errors);
        Assert.Throws<SaxonApiException>(() => compiler.Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:key name='k' match='a' use='.' collation='http://x/c'/>" +
            "<xsl:template name='xsl:initial-template'><r/></xsl:template></xsl:stylesheet>"), null)));
        var error = Assert.Single(errors, e => !e.IsWarning);
        Assert.Equal("XTSE1210", error.ErrorCode!.LocalPart);
        Assert.Equal("The collation used for xsl:key must be capable of generating collation keys", error.Message);
    }

    [Fact]
    public void ATextOnlyVariableUsedAsAStringIsBoundToItsStringValue()
    {
        // Java LetExpression.optimize rewrites <xsl:variable>text</xsl:variable> to bind the
        // text's xs:untypedAtomic value instead of a document node when every reference only
        // atomizes it; the port's note said XSLT's DocumentInstr wasn't ported. The Java
        // reference's -explain shows a cast to xs:untypedAtomic with the type 1AZ.
        var exec = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:param name='p' select=\"'x'\"/>" +
            "<xsl:template name='xsl:initial-template'>" +
            "<xsl:variable name='v'><xsl:value-of select='$p'/>-<xsl:value-of select='$p'/></xsl:variable>" +
            "<r a='{$v}' b='{string-length($v)}'/>" +
            "</xsl:template></xsl:stylesheet>"), null));
        var template = exec.UnderlyingCompiledStylesheet.GetNamedTemplate(
            new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"))!;
        var let = Assert.IsType<LetExpression>(template.Body);
        Assert.IsType<CastExpression>(let.Sequence);
        Assert.Equal(SequenceType.SingleUntypedAtomic, let.RequiredType);
        var result = new XdmDestination();
        var transformer = exec.Load30();
        transformer.CallTemplate(null, result);
        Assert.Equal("<r a=\"x-x\" b=\"3\"/>", result.XdmNode!.ToString());
    }

    [Fact]
    public void AReferenceToAGlobalParameterDependsOnTheRuntimeEnvironment()
    {
        // Java VariableReference.getIntrinsicDependencies adds DEPENDS_ON_RUNTIME_ENVIRONMENT
        // for a reference to a GlobalParam; the port left it out. The Java reference gives true
        // for the reference to $p.
        var exp = _proc.NewXQueryCompiler().Compile("declare variable $p external := 1; $p")
            .UnderlyingCompiledQuery.Expression;
        var refs = new List<VariableReference>();
        ExpressionTool.ProcessExpressionTree(exp, null, (e, _) =>
        {
            if (e is VariableReference vr)
            {
                refs.Add(vr);
            }
            return false;
        });
        var reference = Assert.Single(refs);
        Assert.IsType<GlobalParam>(reference.Binding);
        Assert.NotEqual(0, reference.IntrinsicDependencies & StaticProperty.DependsOnRuntimeEnvironment);
    }

    [Fact]
    public void ALexicalErrorInAnAttributeExpressionIsASyntaxError()
    {
        // Java XQueryParser.parseDirectElementConstructor reports an error from scanning an
        // attribute's content that hasn't been reported yet as XPST0003 at the current token;
        // the port let the tokenizer's error through with no code. The Java reference gives
        // "XPST0003  Invalid character '&' (x26) in expression".
        var reported = new List<Error>();
        var compiler = _proc.NewXQueryCompiler();
        compiler.ErrorReporter = reported.Add;
        Assert.ThrowsAny<SaxonApiException>(() => compiler.Compile("<a b=\"{&amp;}\"/>"));
        var error = Assert.Single(reported);
        Assert.Equal("XPST0003", error.ErrorCode!.LocalName);
        Assert.Equal("Invalid character '&' (x26) in expression", error.Message);
    }

    private static VariableReference SingleVariableReference(Expression exp)
    {
        var refs = new List<VariableReference>();
        ExpressionTool.ProcessExpressionTree(exp, null, (e, _) =>
        {
            if (e is VariableReference vr)
            {
                refs.Add(vr);
            }
            return false;
        });
        return Assert.Single(refs);
    }

    [Fact]
    public void AReferenceToALocalParamOrFlworVariableHasItsDeclaredUType()
    {
        // Java VariableReference.getStaticUType uses the declared type of a LocalParam and a
        // LocalVariableBinding (an XQuery FLWOR clause's variable); the port gave UType.Any for
        // both, with a note that these binding kinds weren't ported. The Java reference gives
        // "decimal" for the xs:integer parameter and "string" for the xs:string variable.
        var exec = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' " +
            "xmlns:xs='http://www.w3.org/2001/XMLSchema'><xsl:template name='t'>" +
            "<xsl:param name='p' as='xs:integer' required='yes'/><xsl:sequence select='$p'/>" +
            "</xsl:template></xsl:stylesheet>"), null));
        var param = SingleVariableReference(
            exec.UnderlyingCompiledStylesheet.GetNamedTemplate(new StructuredQName("", NamespaceUri.Null, "t"))!.Body!);
        Assert.IsType<LocalParam>(param.Binding);
        Assert.Equal(UType.Decimal, param.GetStaticUType(UType.Any));
        var forVar = SingleVariableReference(_proc.NewXQueryCompiler()
            .Compile("for $x as xs:string in ('a', 'b') count $c return $x").UnderlyingCompiledQuery.Expression);
        Assert.IsType<Sagain.Expr.Flwor.LocalVariableBinding>(forVar.Binding);
        Assert.Equal(UType.String, forVar.GetStaticUType(UType.Any));
    }

    [Fact]
    public void AStylesheetsOutputPropertiesDefaultToTheConfigurations()
    {
        // Java PrincipalStylesheetModule.gatherOutputProperties starts from the configuration's
        // default serialization properties; the port started from none. With method=text set
        // as the default, the Java reference writes "x" for <a>x</a>.
        var proc = new Processor();
        proc.Implementation.DefaultSerializationProperties.SetProperty("method", "text");
        var exec = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:template name='xsl:initial-template'><a>x</a></xsl:template></xsl:stylesheet>"), null));
        var sw = new StringWriter();
        var transformer = exec.Load30();
        transformer.CallTemplate(null, transformer.NewSerializer(sw));
        Assert.Equal("x", sw.ToString());
    }

    [Fact]
    public void AnEmptyUseCharacterMapsIsNoCharacterMap()
    {
        // Java SerializerFactory.injectCharacterMapExpander (bug 127): when the stylesheet has a
        // character map but use-character-maps is empty, makeCharacterMapExpander returns null
        // and the Java fails with a NullPointerException. The port writes the output unmapped.
        var exec = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:character-map name='m'><xsl:output-character character='a' string='b'/></xsl:character-map>" +
            "<xsl:output use-character-maps='' omit-xml-declaration='yes'/>" +
            "<xsl:template name='xsl:initial-template'><out>abc</out></xsl:template></xsl:stylesheet>"), null));
        var sw = new StringWriter();
        var transformer = exec.Load30();
        transformer.CallTemplate(null, transformer.NewSerializer(sw));
        Assert.Equal("<out>abc</out>", sw.ToString());
    }

    [Fact]
    public void AStaticVariableWithNoNameIsAStaticError()
    {
        // Java UseWhenFilter.processStaticVariable (bug 128) passes the missing name to
        // StructuredQName.fromLexicalQName and fails with a NullPointerException. The port
        // reports it as an invalid variable name, a static error.
        var errors = new List<Error>();
        var compiler = _proc.NewXsltCompiler();
        compiler.ErrorReporter = errors.Add;
        Assert.Throws<SaxonApiException>(() => compiler.Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:variable static='yes' select='1'/>" +
            "<xsl:template name='xsl:initial-template'><out/></xsl:template></xsl:stylesheet>"), null)));
        var error = Assert.Single(errors);
        Assert.Equal("FOCA0002", error.ErrorCode?.LocalName);
        Assert.StartsWith("Invalid variable name", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAssertInATemplateRuleKeepsBeingAnAssert()
    {
        // Java MessageInstr.copy (bug 129) leaves out isAssert, and every template rule's body is
        // copied, so an xsl:assert there becomes an xsl:message: it fails even when the
        // transformer's assertions are off, and the error names xsl:message. The port copies it.
        var compiler = _proc.NewXsltCompiler();
        compiler.AssertionsEnabled = true;
        var exec = compiler.Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output omit-xml-declaration='yes'/>" +
            "<xsl:template name='xsl:initial-template'><xsl:apply-templates select='1'/></xsl:template>" +
            "<xsl:template match='.'><xsl:assert test='. gt 5'>too small</xsl:assert><a/></xsl:template>" +
            "</xsl:stylesheet>"), null));
        var off = exec.Load30();
        off.AssertionsEnabled = false;
        var sw = new StringWriter();
        off.CallTemplate(null, off.NewSerializer(sw));
        Assert.Equal("<a/>", sw.ToString());

        var on = exec.Load30();
        on.MessageListener = _ => { };
        var ex = Assert.Throws<SaxonApiException>(() => on.CallTemplate(null, on.NewSerializer(new StringWriter())));
        Assert.Contains("xsl:assert", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TransformPostProcessGetsAnEmptyUriWithNoBaseOutputUri()
    {
        // Java TransformFn.Deliverer.postProcess (bug 130) wraps the base output URI in a
        // StringValue, and with no base output URI and no static base URI it's null, so the Java
        // fails with a NullPointerException. The port passes the post-process function "".
        var query = _proc.NewXQueryCompiler().Compile(
            "string(transform(map{'stylesheet-text':'<xsl:stylesheet version=\"3.0\" " +
            "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:template name=\"xsl:initial-template\">" +
            "<a/></xsl:template></xsl:stylesheet>', " +
            "'initial-template':QName('http://www.w3.org/1999/XSL/Transform','initial-template'), " +
            "'post-process':function($u, $r){ 'uri=' || $u }})?output)");
        Assert.Equal("uri=", query.Load().EvaluateSingle()!.ToString());
    }

    [Fact]
    public void CastableOfAnUnatomizedArrayIsFalse()
    {
        // Java CastableExpression's boolean elaborator answers false for an array among the items
        // (checked against the Java with the same expression built directly); the port had left
        // the case out because arrays weren't ported, and failed with XPTY0004.
        var config = _proc.Implementation;
        var array = new Sagain.Ma.Arrays.SimpleArrayItem([Int64Value.MakeIntegerValue(1)]);
        var castable = new CastableExpression(Literal.MakeLiteral(array), BuiltInAtomicType.Integer, false);
        Assert.False(castable.EffectiveBooleanValue(new EarlyEvaluationContext(config)));
    }

    [Fact]
    public void ClearingAnIntRangeToIntMapEmptiesIt()
    {
        // Java IntRangeToIntMap.clear (bug 131) leaves the count alone, so after a clear size()
        // still reports the old ranges and isEmpty() is false. The port resets it.
        var map = new Sagain.Z.IntRangeToIntMap(4);
        map.AddEntry(1, 5, 7);
        map.Clear();
        Assert.Equal(0, map.Count);
        Assert.True(map.IsEmpty);
        Assert.Equal(int.MinValue, map.Get(3));
    }

    [Fact]
    public void AnExposedInitialTemplateNameIsNotAReservedNameError()
    {
        // Java StyleElement.makeQName lets xsl:accept and xsl:expose (XSLAcceptExpose) use the
        // name xsl:initial-template, as xsl:template and xsl:call-template can; the port had left
        // them out and reported XTSE0080. With component="function" the Java's error (checked on
        // the Java reference build) is XTSE3020, as no such function exists.
        var errors = new List<Error>();
        var compiler = _proc.NewXsltCompiler();
        compiler.ErrorReporter = errors.Add;
        Assert.Throws<SaxonApiException>(() => compiler.Compile(new StreamSource(new StringReader(
            "<xsl:package version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' name='http://example.com/p'>" +
            "<xsl:expose component='function' names='xsl:initial-template#0' visibility='public'/>" +
            "<xsl:template name='xsl:initial-template'><a/></xsl:template></xsl:package>"), null)));
        Assert.Equal(["XTSE3020"], errors.Select(e => e.ErrorCode?.LocalName));
    }

    [Fact]
    public void ADynamicCallOfCopyOfWithNoContextItemIsXpdy0002()
    {
        // Java CopyOfFn.call: copy-of#0 called with no context item fails with a
        // NullPointerException on the Java reference (SAXON-BUGS.md 132), where snapshot#0 and
        // name#0 give XPDY0002 "Context item for fn:... is absent". The port gave ().
        var tr = Load("<xsl:sequence select='let $f := copy-of#0 return count($f())'/>");
        var e = Assert.Throws<SaxonApiException>(() => tr.CallTemplate(null, new XdmDestination()));
        Assert.Equal("XPDY0002", e.ErrorCode?.LocalName);
        Assert.Contains("Context item for fn:copy-of is absent", e.Message, StringComparison.Ordinal);
        Assert.Equal("1", Load("<xsl:variable name='d'><a/></xsl:variable><xsl:sequence select='let $f := copy-of#0 return count($d!$f())'/>").CallTemplate(null).ToString());
    }

    [Fact]
    public void AnEQNameOfOneOrNoCharactersIsReadSafely()
    {
        // Java QName.fromEQName reads charAt(0) and charAt(1) before it tests the length, so "Q"
        // and "" fail with StringIndexOutOfBoundsException on the Java reference
        // (SAXON-BUGS.md 133). "Q" is a name in no namespace, as "Qa" is on the Java.
        var q = QName.FromEQName("Q");
        Assert.Equal("Q", q.LocalName);
        Assert.Equal("", q.Uri);
        Assert.Equal("Missing local part in EQName", Assert.Throws<ArgumentException>(() => QName.FromEQName("")).Message);
    }

    [Fact]
    public void AnAmbiguousRuleMatchWarningGoesToTheErrorReporter()
    {
        // Java SimpleMode.reportAmbiguity sends the warning for warning-on-multiple-match to
        // Controller.warning, so the transformer's error reporter gets it; the Java reference
        // reports one XTDE0540 warning and gives "2". The port logged it instead.
        var transformer = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output omit-xml-declaration='yes'/>" +
            "<xsl:mode on-multiple-match='use-last' warning-on-multiple-match='yes'/>" +
            "<xsl:template match='a'>1</xsl:template><xsl:template match='a'>2</xsl:template>" +
            "</xsl:stylesheet>"), null)).Load30();
        var errors = new List<Error>();
        transformer.ErrorReporter = errors.Add;
        var result = transformer.ApplyTemplates(new StreamSource(new StringReader("<a/>"), null));
        Assert.Equal("2", result.ToString());
        var warning = Assert.Single(errors);
        Assert.True(warning.IsWarning);
        Assert.Equal("XTDE0540", warning.ErrorCode?.LocalName);
    }

    [Fact]
    public void AControllerMadeOutsideAStylesheetReportsErrorsAsXslt()
    {
        // Java Controller(Configuration) makes a dummy executable, whose host language is XSLT,
        // so Controller.reportFatalError labels an error from a controller made by
        // EarlyEvaluationContext.newContext or JsonBuilder as XSLT. The Java reference gives
        // "XSLT" here; the port made those controllers with no executable, leaving it unset.
        var controller = new EarlyEvaluationContext(_proc.Implementation).NewContext().Controller!;
        var reported = new List<IXmlProcessingError>();
        controller.ErrorReporter = new ListReporter(reported);
        var err = new Sagain.Trans.XPathException("boom", "FOER0000");
        controller.ReportFatalError(err);
        Assert.Equal("XSLT", err.HostLanguage);
        Assert.Single(reported);
        Assert.Equal(HostLanguage.XSLT, new Executable(_proc.Implementation).HostLanguage);
    }

    [Fact]
    public void StaticBaseUriWithNoStaticBaseUriIsEmpty()
    {
        // Java StaticBaseUri.makeFunctionCall makes new AnyURIValue(null) when there's no static
        // base URI (an s9api XQueryCompiler with no base URI), so compiling static-base-uri()
        // fails with NullPointerException on the Java reference (SAXON-BUGS.md 134). The port
        // gives the empty sequence, the function's result for an absent static base URI.
        var query = _proc.NewXQueryCompiler().Compile("count(static-base-uri())");
        Assert.Equal("0", query.Load().EvaluateSingle()!.ToString());
    }

    [Theory]
    [InlineData("1 +", "Static error in {1 +} at char 4 ")]
    [InlineData("  1 2", "Static error in {  1 2} at char 6 ")]
    [InlineData("1 +\n  (2, 3", "Static error in {1 +\\n  (2, 3} on line 2 at column 9 ")]
    public void AQuerySyntaxErrorMessageGivesTheJavasColumn(string query, string start)
    {
        // Java StandardErrorReporter.constructFirstLine adds 1 to a NestedLocation's column,
        // which counts from 0. The port's location for an expression that stands alone counts
        // columns from 1 already (SAXON-BUGS.md 25), so the message gave one column more than
        // the Java's. Each expected start is what the Java reference's Query command reports.
        var logger = new ListLogger();
        var compiler = _proc.NewXQueryCompiler();
        compiler.UnderlyingStaticContext.ErrorReporter = new StandardErrorReporter(logger);
        Assert.ThrowsAny<SaxonApiException>(() => compiler.Compile(query));
        Assert.StartsWith(start, logger.Lines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void AFlworTraceClauseWritesEachTuplesItems()
    {
        // Java XQueryParser.parseTraceClause and DiagnosticClausePull.nextTuple: Saxon's trace
        // clause writes the items of its expression for each tuple. The lines are what the Java
        // reference gives for count(...), which pulls the tuples.
        var logger = new ListLogger();
        var ev = _proc.NewXQueryCompiler().Compile("count(for $x in 1 to 3 trace ($x, 'a') return $x)").Load();
        ev.TraceFunctionLogger = logger;
        Assert.Equal("3", ev.EvaluateSingle()!.ToString());
        Assert.Equal(
            ["FLWOR<- 1/1: xs:integer: 1", "FLWOR<- 1/2: xs:string: a", "FLWOR<- 2/1: xs:integer: 2",
             "FLWOR<- 2/2: xs:string: a", "FLWOR<- 3/1: xs:integer: 3", "FLWOR<- 3/2: xs:string: a"],
            logger.Lines);
    }

    [Fact]
    public void AFlworTraceClauseWithNoTraceDestinationWritesNothing()
    {
        // Java DiagnosticClausePull.nextTuple passes the trace function's destination to
        // Trace.traceItem without testing it for null, so with the destination set to null the
        // Java reference fails with NullPointerException (SAXON-BUGS.md 135). The port writes
        // nothing, as fn:trace does.
        var ev = _proc.NewXQueryCompiler().Compile("count(for $x in 1 to 3 trace $x return $x)").Load();
        ev.TraceFunctionLogger = null;
        Assert.Equal("3", ev.EvaluateSingle()!.ToString());
    }

    [Fact]
    public void InliningALetClauseLeavesNoTraceClausesNextToEachOther()
    {
        // Java FLWORExpression.optimize: after inlining or removing let clauses, removes a trace
        // clause that follows another, so the clause before the let isn't traced twice. The
        // Java reference's listener sees these events.
        var compiler = _proc.NewXQueryCompiler();
        compiler.CompileWithTracing = true;
        var ev = compiler.Compile(
            "declare function local:f() { for $x in 1 to 2 let $y := $x where $x gt 0 return $y }; local:f()").Load();
        var recorder = new ClauseRecorder();
        ev.TraceListener = recorder;
        Assert.Equal("1 2", string.Join(" ", ev.Evaluate().Select(i => i.ToString())));
        string[] tuple = ["enter {condition=. gt 0}", "enter {var=$x}", "leave", "leave"];
        Assert.Equal([.. tuple, .. tuple, .. tuple], recorder.Events);
    }

    private sealed class ClauseRecorder : ITraceListener
    {
        public List<string> Events { get; } = [];

        public void SetOutputDestination(Logger stream)
        {
        }

        public void Open(Controller controller)
        {
        }

        public void Close()
        {
        }

        public void Enter(Sagain.Trace.ITraceable instruction, IDictionary<string, object?> properties, IXPathContext context)
        {
            if (instruction is Sagain.Expr.Flwor.ClauseInfo)
            {
                Events.Add("enter {" + string.Join(", ", properties.Select(p => p.Key + "=" + p.Value)) + "}");
            }
        }

        public void Leave(Sagain.Trace.ITraceable instruction)
        {
            if (instruction is Sagain.Expr.Flwor.ClauseInfo)
            {
                Events.Add("leave");
            }
        }

        public void StartCurrentItem(IItem currentItem)
        {
        }

        public void EndCurrentItem(IItem currentItem)
        {
        }

        public object? Checkpoint() => null;

        public void Recover(object? checkpoint, Sagain.Trans.XPathException err)
        {
        }

        public void StartRuleSearch()
        {
        }

        public void EndRuleSearch(object rule, Sagain.Trans.Mode mode, IItem item)
        {
        }
    }

    private const string NamedTemplateInstructionStylesheet =
        "<xsl:stylesheet version='4.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xs='http://www.w3.org/2001/XMLSchema'" +
        " xmlns:my='urn:my' extension-element-prefixes='my' exclude-result-prefixes='#all'>" +
        "<xsl:output omit-xml-declaration='yes'/>" +
        "<xsl:template name='my:t'>" +
        "<xsl:param name='b' as='xs:boolean' select='false()'/><xsl:param name='n' as='xs:integer' select='0'/>" +
        "<xsl:param name='s' as='xs:string' select=\"''\"/><xsl:param name='seq' as='xs:integer*' select='()'/>" +
        "<r b='{$b}' n='{$n + 1}' s='{$s}' seq='{count($seq)}'/></xsl:template>" +
        "<xsl:template name='my:count'><xsl:param name='n' as='xs:integer'/>" +
        "<xsl:choose><xsl:when test='$n gt 0'><my:count n='{$n - 1}'/></xsl:when><xsl:otherwise>done</xsl:otherwise></xsl:choose>" +
        "</xsl:template>" +
        "<xsl:template name='xsl:initial-template'>" +
        "<out><my:t b='yes' n='{1+1}' s=\"a{'b'}c\" seq='1 to 5' other='x'/><my:t/><my:count n='20000'/></out>" +
        "</xsl:template></xsl:stylesheet>";

    [Fact]
    public void AnXslt4ElementWithANamedTemplatesNameCallsIt()
    {
        // Java AbsentExtensionElement.processAllAttributes: in XSLT 4.0, an extension instruction
        // with the name of a named template calls it, each attribute that names a parameter giving
        // its value (a boolean through saxon:yes-no-boolean, another single atomic type from the
        // attribute value template as untyped atomic, anything else as an XPath expression).
        // The port reported XTDE1450. The expected output is the Java reference's; the deep
        // recursion is a tail call (AbsentExtensionElement.markTailCalls).
        var tr = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(NamedTemplateInstructionStylesheet), null)).Load30();
        Assert.Equal("<out><r b=\"true\" n=\"3\" s=\"abc\" seq=\"5\"/><r b=\"false\" n=\"1\" s=\"\" seq=\"0\"/>done</out>",
            tr.CallTemplate(null).ToString().Replace("\n", "").Replace("   ", ""));
    }

    [Fact]
    public void AnXslt4ElementCallingANamedTemplateMustGiveItsRequiredParameters()
    {
        // Java AbsentExtensionElement.processAllAttributes reports XTSE0690 for a required
        // parameter with no attribute, with the Java reference's message.
        var compiler = _proc.NewXsltCompiler();
        var errors = new List<IXmlProcessingError>();
        compiler.SetErrorList(errors);
        Assert.Throws<SaxonApiException>(() => compiler.Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='4.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:my='urn:my' extension-element-prefixes='my'>" +
            "<xsl:template name='my:t'><xsl:param name='p' required='yes'/><xsl:value-of select='$p'/></xsl:template>" +
            "<xsl:template name='xsl:initial-template'><out><my:t/></out></xsl:template></xsl:stylesheet>"), null)));
        var error = Assert.Single(errors, e => !e.IsWarning);
        Assert.Equal("XTSE0690", error.ErrorCode!.LocalPart);
        Assert.Equal("No value supplied for required parameter $p", error.Message);
    }

    [Theory]
    [InlineData("document{<a/>}", "DocumentImpl")]
    [InlineData("parse-xml-fragment('<a/>')", "DocumentImpl")]
    [InlineData("analyze-string('a', 'a')", "ElementImpl")]
    [InlineData("json-to-xml('[1]')", "DocumentImpl")]
    [InlineData("parse-xml('<a/>')", "TinyDocumentImpl")]
    public void TemporaryTreesAreOfTheConfigurationsTreeModel(string query, string nodeClass)
    {
        // Java Controller.makeBuilder: the trees a controller builds (here a document
        // constructor's, parse-xml-fragment's, analyze-string's and json-to-xml's) are of its
        // tree model, the configuration's unless set; parse-xml always builds a tiny tree. The
        // port always built tiny trees. The classes are the ones a Java check program saw with
        // Feature.TREE_MODEL set to the linked tree.
        var proc = new Processor();
        proc.Implementation.DefaultTreeModel = Sagain.Om.TreeModel.LinkedTree;
        var node = (XdmNode)proc.NewXQueryCompiler().Compile(query).Load().EvaluateSingle()!;
        Assert.Equal(nodeClass, node.UnderlyingNode.GetType().Name);
    }

    [Fact]
    public void ASequenceWritersTreesAreOfTheControllersTreeModel()
    {
        // Java SequenceWriter.createTree: a tree built from events written to a sequence is of
        // the controller's tree model (here the linked tree), or a linked tree when a mutable
        // one is asked for; the port always built a tiny tree.
        var proc = new Processor();
        proc.Implementation.DefaultTreeModel = Sagain.Om.TreeModel.LinkedTree;
        var controller = new Controller(proc.Implementation);
        var collector = controller.AllocateSequenceOutputter();
        collector.Open();
        collector.StartDocument(Sagain.Event.ReceiverOption.None);
        collector.EndDocument();
        collector.StartDocument(Sagain.Event.ReceiverOption.MutableTree);
        collector.EndDocument();
        collector.Close();
        Assert.IsType<Sagain.Tree.Linked.DocumentImpl>(collector.List[0]);
        Assert.IsType<Sagain.Tree.Linked.DocumentImpl>(collector.List[1]);

        var tiny = new Controller(_proc.Implementation).AllocateSequenceOutputter();
        tiny.Open();
        tiny.StartDocument(Sagain.Event.ReceiverOption.MutableTree);
        tiny.EndDocument();
        tiny.Close();
        Assert.IsType<Sagain.Tree.Linked.DocumentImpl>(tiny.FirstItem);
    }

    [Fact]
    public void DocAndSaxonDocBuildTreesOfTheControllersTreeModel()
    {
        // Java DocumentFn.makeDoc and SaxonDoc build the document with Controller.makeBuilder, so
        // with the linked tree set they give linked trees (as a Java check program saw); the
        // port parsed them into tiny trees.
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "<a> <b/> </a>");
            var uri = new Uri(file).AbsoluteUri;
            var proc = new Processor();
            proc.Implementation.DefaultTreeModel = Sagain.Om.TreeModel.LinkedTree;
            var doc = (XdmNode)proc.NewXQueryCompiler().Compile("doc('" + uri + "')").Load().EvaluateSingle()!;
            Assert.IsType<Sagain.Tree.Linked.DocumentImpl>(doc.UnderlyingNode);
            var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:saxon='http://saxon.sf.net/'>" +
                      "<xsl:template name='xsl:initial-template'><xsl:sequence select=\"saxon:doc('" + uri + "', map{})\"/></xsl:template>" +
                      "</xsl:stylesheet>";
            var tr = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
            var sdoc = (XdmNode)tr.CallTemplate(null);
            Assert.IsType<Sagain.Tree.Linked.DocumentImpl>(sdoc.UnderlyingNode);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void APipelineCarriesParseOptionsAndAnErrorReporter()
    {
        // Java Configuration.makePipelineConfiguration gives the configuration's parse options
        // and a new error reporter; Controller.makePipelineConfiguration the controller's error
        // reporter and the controller; the copy constructor keeps them. The port's pipeline had
        // none of them.
        var config = _proc.Implementation;
        var pipe = config.MakePipelineConfiguration();
        Assert.Same(config.ParseOptions.Model, pipe.ParseOptions.Model);
        Assert.NotNull(pipe.ParseOptions.ErrorReporter);
        var controller = new Controller(config);
        var cpipe = controller.MakePipelineConfiguration();
        Assert.Same(controller, cpipe.Controller);
        Assert.Same(controller.ErrorReporter, cpipe.ErrorReporter);
        var copy = new Sagain.Event.PipelineConfiguration(cpipe);
        Assert.Same(cpipe.ParseOptions, copy.ParseOptions);
        Assert.Same(controller, copy.Controller);
        Assert.Equal(HostLanguage.XSLT, copy.HostLanguage);
    }

    [Fact]
    public void CompilingABuiltStylesheetTreeUsesTheCompilationThatBuiltIt()
    {
        // Java XsltCompiler.compilePackage and Compilation.compilePackage: a source that is an
        // already-built stylesheet tree (a linked DocumentImpl whose document element is a
        // StyleElement) is compiled as it is, with the compilation that built it; the port
        // parsed it again with a new one. Here the static parameter given to the first
        // compilation is still there, so the package compiles and $v is "from A", as on the
        // Java reference; parsing the text again gives XTDE0050, as there.
        const string xsl = "<xsl:package version='3.0' name='urn:p' package-version='1' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
                           "<xsl:param name='p' static='yes' required='yes'/>" +
                           "<xsl:variable name='v' select='$p' visibility='public'/></xsl:package>";
        var compilerA = _proc.NewXsltCompiler();
        compilerA.SetParameter(new QName("p"), new XdmAtomicValue("from A"));
        var compilationA = new Sagain.Style.Compilation(_proc.Implementation, new Sagain.Trans.CompilerInfo(compilerA.UnderlyingCompilerInfo));
        compilationA.SetMinimalPackageData();
        var doc = Sagain.Style.StylesheetModule.LoadStylesheetModule(
            new StreamSource(new StringReader(xsl), null), true, compilationA, NestedIntegerValue.Two)!;

        var compilerB = _proc.NewXsltCompiler();
        var pack = compilerB.CompilePackage(new NodeSource(doc));
        compilerB.ImportPackage(pack);
        var tr = compilerB.Compile(new StreamSource(new StringReader(
            "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'><xsl:use-package name='urn:p'/>" +
            "<xsl:template name='xsl:initial-template'><xsl:value-of select='$v'/></xsl:template></xsl:stylesheet>"), null)).Load30();
        Assert.EndsWith("from A", tr.CallTemplate(null).ToString(), StringComparison.Ordinal);

        var e = Assert.Throws<SaxonApiException>(() => _proc.NewXsltCompiler().CompilePackage(new StreamSource(new StringReader(xsl), null)));
        Assert.Equal("No value was supplied for the required static parameter $p", e.Message);
    }

    [Theory]
    [InlineData("function($a){$a}")]
    [InlineData("map{1:2}")]
    [InlineData("[1,2]")]
    [InlineData("concat#2")]
    public void AFunctionItemsUTypeIsFunction(string expression)
    {
        // Java UType.getUType(Item): a function item (maps and arrays are function items) gives
        // UType.FUNCTION; the port gave VOID. It shows in the message for a variable given a
        // value of the wrong type, which on the Java reference ends "supplied value has type
        // function" for each of these.
        var compiler = _proc.NewXPathCompiler();
        var value = compiler.Evaluate(expression, null);
        Assert.Equal(UType.Function, UType.GetUType((IItem)value.Unwrap().Head()!));

        var typed = _proc.NewXPathCompiler();
        typed.DeclareVariable(new QName("x"), XdmAtomicType.Integer, OccurrenceIndicator.One);
        var selector = typed.Compile("$x").Load();
        var e = Assert.ThrowsAny<Exception>(() => selector.SetVariable(new QName("x"), value));
        Assert.Equal("Required type is xs:integer; supplied value has type function", e.Message);
    }

    [Fact]
    public void TheChoiceOfAnyItemIncludesFunctions()
    {
        // Java ChoiceItemType.CHOICE_OF_ANY includes function(*); the port's left it out, so
        // item() didn't subsume a choice with a function member. On the Java reference,
        // item() SUBSUMES (element()|function(*)), and the choice is SUBSUMED_BY item().
        var th = _proc.Implementation.TypeHierarchy;
        var choice = ChoiceItemType.Of(Sagain.Type.GNode.NodeKindType.Element, AnyFunctionType.Instance);
        Assert.Equal(Affinity.Subsumes, th.Relationship(AnyItemType.Instance, choice));
        Assert.Equal(Affinity.SubsumedBy, th.Relationship(choice, AnyItemType.Instance));
        Assert.Contains(AnyFunctionType.Instance, ChoiceItemType.ChoiceOfAny.MemberTypes);
    }

    private sealed class ListLogger : Logger
    {
        public List<string> Lines { get; } = [];

        public override void Println(string message, int severity) => Lines.Add(message);
    }

    private sealed class ListReporter(List<IXmlProcessingError> list) : IErrorReporter
    {
        public void Report(IXmlProcessingError processingError) => list.Add(processingError);
    }
}
