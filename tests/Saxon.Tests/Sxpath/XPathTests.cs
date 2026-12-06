// New in the port: tests of the XPath parser, compiler and API that the reference answers
// (XPathReferenceTests) can't show: the Java bugs the port doesn't keep, what isn't ported
// yet, and the API's own checks.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Sxpath;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Tests.Sxpath;

public class XPathTests
{
    private readonly Configuration _config = new();

    private XPathExpression Compile(string xpath) => new XPathEvaluator(_config).CreateExpression(xpath);

    private IList<IItem> Run(string xpath, INodeInfo? doc = null)
    {
        var xpe = Compile(xpath);
        return xpe.Evaluate(xpe.CreateDynamicContext(doc));
    }

    private INodeInfo Doc(string xml) => (INodeInfo)_config.BuildDocumentTree(new StringReader(xml), null).RootNode;

    [Theory]
    [InlineData("a/b")]
    [InlineData("a")]
    [InlineData("a[@x = 1]")]
    public void APathOrFilterCostsLessThanTheMaximum(string xpath)
    {
        // SAXON-BUGS.md 23: the Java takes the larger of the cost and MAX_COST, so these cost
        // 1e9 or more there.
        var cost = Compile(xpath).InternalExpression.Cost;
        Assert.True(cost < Expression.MaxCost, $"cost {cost}");
    }

    [Fact]
    public void AConstantRangeFromZeroIsAsLongAsItSays()
    {
        // SAXON-BUGS.md 24: the Java's constant folding makes 0 to 10^20 empty; worked out at
        // run time it's too long for Saxon, as here.
        var e = Assert.Throws<XPathException>(() => Run("(0 to 100000000000000000000)[3]"));
        Assert.Equal("XPDY0130", e.ErrorCodeQName?.LocalPart);
        var e2 = Assert.Throws<XPathException>(() => Run("let $z := 0 return ($z to 100000000000000000000)[3]"));
        Assert.Equal("XPDY0130", e2.ErrorCodeQName?.LocalPart);
        Assert.Equal(["0", "1"], Run("0 to 1").Select(i => i.StringValue));
    }

    [Fact]
    public void XPathFourNeedsSaxonPE()
    {
        var ic = new IndependentContext(_config);
        var e = Assert.Throws<LicenseException>(() => ic.SetXPathLanguageLevel(40));
        Assert.Equal("Requested feature (XPath 4.0) requires Saxon-PE", e.Message);
        Assert.Equal(LicenseException.WrongConfiguration, e.Reason);
    }

    [Theory]
    [InlineData("true()")]
    [InlineData("1 instance of map(*)")]
    [InlineData("'a' || 'b'")]
    [InlineData("map { 1 : 2 }")]
    [InlineData("[1, 2]")]
    [InlineData("1 castable as xs:numeric")]
    public void WhatIsNotPortedYetSaysSo(string xpath) =>
        Assert.Throws<NotSupportedException>(() => Compile(xpath));

    [Fact]
    public void WarningsGoToTheWarningHandler()
    {
        var ev = new XPathEvaluator(_config);
        var warnings = new List<string?>();
        ev.StaticContext.WarningHandler = (message, code, location) => warnings.Add(code);
        ev.CreateExpression("//a[0]");
        ev.CreateExpression("true/x");
        Assert.Equal(["SXWN9046", "SXWN9040"], warnings);
    }

    [Fact]
    public void ASyntaxErrorSaysWhere()
    {
        var e = Assert.Throws<XPathException>(() => Compile("1 +\n  (2, 3"));
        Assert.Equal("XPST0003", e.ErrorCodeQName?.LocalPart);
        Assert.True(e.IsSyntaxError);
        Assert.True(e.IsStaticError);
        // SAXON-BUGS.md 25: the Java says line 0, column 8.
        Assert.Equal(2, e.Location?.LineNumber);
        Assert.Equal(9, e.Location?.ColumnNumber);
        var e2 = Assert.Throws<XPathException>(() => Compile("1 +"));
        Assert.Equal(1, e2.Location?.LineNumber);
        Assert.Equal(4, e2.Location?.ColumnNumber);
        // A static error that isn't a syntax error: the same on the Java.
        var e3 = Assert.Throws<XPathException>(() => Compile("\n\n$x"));
        Assert.Equal(3, e3.Location?.LineNumber);
        Assert.Equal(2, e3.Location?.ColumnNumber);
    }

    [Fact]
    public void EveryExternalVariableNeedsAValue()
    {
        var ev = new XPathEvaluator(_config);
        var x = ev.StaticContext.DeclareVariable(NamespaceUri.Null, "x");
        var xpe = ev.CreateExpression("$x + 1");
        var dc = xpe.CreateDynamicContext();
        var e = Assert.Throws<XPathException>(() => xpe.Iterate(dc));
        Assert.Equal("No value has been supplied for variable $x", e.Message);
        dc.SetVariable(x, Int64Value.MakeIntegerValue(41));
        Assert.Equal("42", Assert.Single(xpe.Evaluate(dc)).StringValue);
    }

    [Fact]
    public void AVariableMustComeFromTheSameStaticContext()
    {
        var ev = new XPathEvaluator(_config);
        ev.StaticContext.DeclareVariable(NamespaceUri.Null, "x");
        var other = new IndependentContext(_config).DeclareVariable(NamespaceUri.Null, "y");
        var xpe = ev.CreateExpression("$x");
        var e = Assert.Throws<XPathException>(() => xpe.CreateDynamicContext().SetVariable(other, EmptySequence.Instance));
        Assert.StartsWith("Supplied XPathVariable is bound to the wrong slot", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AVariableValueMustMatchItsType()
    {
        var ev = new XPathEvaluator(_config);
        var x = ev.StaticContext.DeclareVariable(NamespaceUri.Null, "x");
        x.RequiredType = Saxon.Type.BuiltInAtomicType.Integer.One();
        var xpe = ev.CreateExpression("$x");
        var e = Assert.Throws<XPathException>(() => xpe.CreateDynamicContext().SetVariable(x, new StringValue("a")));
        Assert.Equal("XPTY0004", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void UndeclaredVariablesCanBeAllowed()
    {
        var ev = new XPathEvaluator(_config);
        ev.StaticContext.IsAllowUndeclaredVariables = true;
        var xpe = ev.CreateExpression("$late");
        var v = ev.StaticContext.GetExternalVariable(new StructuredQName("", NamespaceUri.Null, "late"));
        Assert.NotNull(v);
        var dc = xpe.CreateDynamicContext();
        dc.SetVariable(v, new StringValue("here"));
        Assert.Equal("here", Assert.Single(xpe.Evaluate(dc)).StringValue);
    }

    [Fact]
    public void NamespacesComeFromTheStaticContext()
    {
        var doc = Doc("<r xmlns:p='urn:p'><p:a/><a/></r>");
        var ev = new XPathEvaluator(_config);
        ev.StaticContext.DeclareNamespace("q", NamespaceUri.Of("urn:p"));
        var xpe = ev.CreateExpression("/r/q:a");
        Assert.Single(xpe.Evaluate(xpe.CreateDynamicContext(doc)));
        var e = Assert.Throws<XPathException>(() => ev.CreateExpression("/r/p:a"));
        Assert.Equal("XPST0081", e.ErrorCodeQName?.LocalPart);
        ev.StaticContext.SetNamespaces((INodeInfo)Run("/r", doc)[0]);
        xpe = ev.CreateExpression("/r/p:a");
        Assert.Single(xpe.Evaluate(xpe.CreateDynamicContext(doc)));
    }

    [Fact]
    public void TheDefaultElementNamespaceAppliesToNameTests()
    {
        var doc = Doc("<r xmlns='urn:d'><a/></r>");
        var ev = new XPathEvaluator(_config);
        var xpe = ev.CreateExpression("/r/a");
        Assert.Empty(xpe.Evaluate(xpe.CreateDynamicContext(doc)));
        ev.StaticContext.DefaultElementNamespace = NamespaceUri.Of("urn:d");
        xpe = ev.CreateExpression("/r/a");
        Assert.Single(xpe.Evaluate(xpe.CreateDynamicContext(doc)));
    }

    [Fact]
    public void TheContextItemMustMatchItsRequiredType()
    {
        var ev = new XPathEvaluator(_config);
        ev.StaticContext.SetRequiredContextItemType(Saxon.Type.BuiltInAtomicType.Integer);
        var xpe = ev.CreateExpression(". + 1");
        Assert.Equal("3", xpe.EvaluateSingle(xpe.CreateDynamicContext(Int64Value.MakeIntegerValue(2)))?.StringValue);
        Assert.Throws<XPathException>(() => xpe.CreateDynamicContext(new StringValue("a")));
    }

    [Fact]
    public void EffectiveBooleanValueAndSingleResults()
    {
        var xpe = Compile("(1, 2)[. > 1]");
        Assert.True(xpe.EffectiveBooleanValue(xpe.CreateDynamicContext()));
        Assert.Equal("2", xpe.EvaluateSingle(xpe.CreateDynamicContext())?.StringValue);
        var empty = Compile("()");
        Assert.Null(empty.EvaluateSingle(empty.CreateDynamicContext()));
        Assert.False(empty.EffectiveBooleanValue(empty.CreateDynamicContext()));
    }

    [Theory]
    [InlineData("1 instance of xs:integer", "true")]
    [InlineData("$i instance of xs:string", "false")]
    [InlineData("(1 to $i) instance of xs:integer*", "true")]
    [InlineData("(1, 2) instance of xs:integer?", "false")]
    [InlineData("('1', '2') castable as xs:integer", "false")]
    [InlineData("() castable as xs:integer", "false")]
    public void TypeTestsThatCanBeAnsweredStaticallyAre(string xpath, string expected)
    {
        var ev = new XPathEvaluator(_config);
        ev.StaticContext.DeclareVariable(NamespaceUri.Null, "i").RequiredType =
            SequenceType.MakeOne(Saxon.Type.BuiltInAtomicType.Integer);
        var lit = Assert.IsAssignableFrom<Literal>(ev.CreateExpression(xpath).InternalExpression);
        Assert.Equal(expected, lit.GroundedValue.StringValue);
    }

    [Fact]
    public void TypeTestsLeftUntilRunTimeAreNotLiterals()
    {
        var xpe = Compile("//a instance of element(a)+");
        Assert.IsType<InstanceOfExpression>(xpe.InternalExpression);
        Assert.EndsWith(" instance of element(Q{}a)+)", xpe.InternalExpression.ToString(), StringComparison.Ordinal);
        Assert.IsType<CastableExpression>(Compile("//a castable as xs:integer").InternalExpression);
    }

    [Fact]
    public void TheOptimizerMakesSubscriptsAndRangeTests()
    {
        // Checked against the Java's plans in XPathReference.inputs.txt; these check the classes.
        Assert.IsType<FirstItemExpression>(Compile("(//a)[1]").InternalExpression);
        Assert.IsType<SubscriptExpression>(Compile("(//a)[2]").InternalExpression);
        var range = Assert.IsType<IntegerRangeTest>(Compile("//a/@id = (2 to 3)").InternalExpression);
        Assert.IsType<Literal>(range.Min);
        var doc = Doc("<r><a id='1'/><a id='2.0'/><a id='x'/></r>");
        Assert.Equal("true", Run("/r/a[2]/@id = (2 to 3)", doc).Single().StringValue);
        var e = Assert.Throws<XPathException>(() => Run("/r/a[3]/@id = (2 to 3)", doc));
        Assert.Equal("FORG0001", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void TreatAsFailsWithXpdy0050()
    {
        var doc = Doc("<r><a/><a/></r>");
        var e = Assert.Throws<XPathException>(() => Run("/r/a treat as element(a)", doc));
        Assert.Equal("XPDY0050", e.ErrorCodeQName?.LocalPart);
        e = Assert.Throws<XPathException>(() => Run("/r treat as document-node()", doc));
        Assert.Equal("XPDY0050", e.ErrorCodeQName?.LocalPart);
        Assert.Equal(2, Run("/r/a treat as element(a)+", doc).Count);
    }

    [Fact]
    public void AnAttributeTestWithAComplexTypeWarns()
    {
        var ev = new XPathEvaluator(_config);
        var warnings = new List<string?>();
        ev.StaticContext.WarningHandler = (message, code, location) => warnings.Add(code);
        ev.CreateExpression("@a instance of attribute(a, xs:anyType)");
        Assert.Equal(["SXWN9041"], warnings);
    }
}
