// New in the port: tests of the XPath parser, compiler and API that the reference answers
// (XPathReferenceTests) can't show: the Java bugs the port doesn't keep, what isn't ported
// yet, and the API's own checks.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Tests.Sxpath;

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
    [InlineData("xml-to-json(json-to-xml('{\"k\": 1}')//@key)")]
    [InlineData("xml-to-json(json-to-xml('[\"x\"]')//text())")]
    [InlineData("xml-to-json((json-to-xml('[1]')/*/namespace::*)[1])")]
    public void XmlToJsonNeedsADocumentOrElement(string xpath)
    {
        // SAXON-BUGS.md 55: the Java throws IllegalArgumentException for an attribute and gives
        // "" for a text node.
        var e = Assert.Throws<XPathException>(() => Run(xpath));
        Assert.Equal("FOJS0006", e.ErrorCodeQName?.LocalPart);
    }

    [Theory]
    [InlineData("parse-xml('<a>')")]
    [InlineData("parse-xml('<p:a/>')")]
    [InlineData("parse-xml('<a/><b/>')")]
    [InlineData("parse-xml('')")]
    [InlineData("parse-xml-fragment('<a>')")]
    [InlineData("parse-xml-fragment('<p:a/>')")]
    [InlineData("parse-xml-fragment('<?xml version=\"1.0\"?><a/>')")]
    [InlineData("parse-xml-fragment('<?xml version=\"1.0\" encoding=\"utf-8\" standalone=\"yes\"?><a/>')")]
    [InlineData("parse-xml-fragment('<!DOCTYPE a><a/>')")]
    public void ParsingErrorsAreFodc0006(string xpath)
    {
        // As in the Java (checked with net.sf.saxon.Query); the parsers' messages differ.
        var e = Assert.Throws<XPathException>(() => Run(xpath));
        Assert.Equal("FODC0006", e.ErrorCodeQName?.LocalPart);
    }

    [Fact]
    public void ParseXmlReadsExternalEntitiesInFiles()
    {
        // SECURITY.md: a file: entity is read, as the Java's parser reads it; others aren't.
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "TEXT");
            var uri = new Uri(path).AbsoluteUri;
            var result = Run($"string(parse-xml('<!DOCTYPE a [<!ENTITY e SYSTEM \"{uri}\">]><a>&e;</a>'))");
            Assert.Equal("TEXT", Assert.Single(result).StringValue);
            var e = Assert.Throws<XPathException>(() =>
                Run("parse-xml('<!DOCTYPE a [<!ENTITY e SYSTEM \"http://example.invalid/e\">]><a>&e;</a>')"));
            Assert.True(e.HasErrorCode("FODC0006"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("resolve-uri('http://x/a b')")]
    [InlineData("resolve-uri('http://x/a b', 'http://h/')")]
    public void AnAbsoluteUriWithSpacesIsReturnedAsItIs(string xpath)
    {
        // SAXON-BUGS.md 56: the Java gives http://x/a%20b.
        Assert.Equal("http://x/a b", Assert.Single(Run(xpath)).StringValue);
    }

    [Theory]
    [InlineData("resolve-uri('a', 'jar:file:/x.jar!/a/b')")]
    [InlineData("resolve-uri('a', 'file:////server/share/b')")]
    public void ResolvingAgainstJarAndUncBasesIsNotPortedYet(string xpath)
    {
        // The Java resolves these with java.net.URL and its protocol handlers.
        var e = Assert.Throws<NotSupportedException>(() => Run(xpath));
        Assert.Contains("isn't ported yet", e.Message, StringComparison.Ordinal);
    }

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

    private const string MapNs = "Q{http://www.w3.org/2005/xpath-functions/map}";

    [Theory]
    [InlineData("map { 'a' : 1, 'b' : 2, 'c' : 3 }", "2")]
    [InlineData("map:put(map { 'a' : 1, 'b' : 2, 'c' : 3 }, 'd', 4)", "3")]
    [InlineData("map:merge((1 to 10) ! map { . : . })", "9")]
    public void RemovingAKeyTwiceRemovesItOnce(string map, string size)
    {
        // SAXON-BUGS.md 30: the Java's RemovalsList counts the second removal too, giving 1, 2 and 8.
        var m = map.Replace("map:", MapNs);
        var result = Run($"let $m := {MapNs}remove({m}, ({m} => {MapNs}keys())[1]) return {MapNs}size({MapNs}remove($m, ({m} => {MapNs}keys())[1]))");
        Assert.Equal([size], result.Select(i => i.StringValue));
    }

    [Theory]
    [InlineData(39)]
    [InlineData(40)]
    [InlineData(100)]
    public void AMapLiteralKeepsXPath31KeyRulesWhateverItsSize(int entries)
    {
        // SAXON-BUGS.md 31: the Java gives a literal map of 40 or more string keys XPath 4.0's
        // rules, so xs:hexBinary('0A') and xs:base64Binary('Cg==') became the same key.
        var literal = "map { " + string.Join(", ", Enumerable.Range(1, entries).Select(i => $"'k{i}' : {i}")) + " }";
        var result = Run($"{MapNs}size({MapNs}put({MapNs}put({literal}, xs:hexBinary('0A'), 1), xs:base64Binary('Cg=='), 2))");
        Assert.Equal([(entries + 2).ToString(System.Globalization.CultureInfo.InvariantCulture)], result.Select(i => i.StringValue));
    }

    [Fact]
    public void AMergedMapKeepsXPath31KeyRules()
    {
        // SAXON-BUGS.md 32: the Java's elaborated map:merge#1 gives the merged map XPath 4.0's
        // rules, so xs:hexBinary('0A') and xs:base64Binary('Cg==') became the same key (3, not 4).
        var result = Run($"{MapNs}size({MapNs}put({MapNs}put({MapNs}merge((map {{ 'a' : 1 }}, map {{ 'b' : 2 }})), xs:hexBinary('0A'), 1), xs:base64Binary('Cg=='), 2))");
        Assert.Equal(["4"], result.Select(i => i.StringValue));
    }

    [Theory]
    [InlineData("for $i in (1, 3) return apply(map { 1 : 2 }, [$i, 3])")]
    [InlineData("for $i in (1, 3) return apply([7, 8, 9], [$i, 3])")]
    public void ApplyWithTooManyArgumentsFailsWhenTheArrayIsBuiltAtRunTime(string xpath)
    {
        // SAXON-BUGS.md 33: the Java rewrites these as map:get or array:get on the first member,
        // giving 2 (and 7 9) instead of FOAP0001.
        var e = Assert.Throws<XPathException>(() => Run(xpath));
        Assert.Equal("FOAP0001", e.ErrorCodeQName?.LocalPart);
        Assert.Equal(["2", "4"], Run("for $i in (1, 3) return apply(map { 1 : 2, 3 : 4 }, [$i])").Select(i => i.StringValue));
    }

    [Fact]
    public void AnEmptyArrayIsAnInstanceOfEveryArrayType()
    {
        // SAXON-BUGS.md 34: the Java takes array(xs:string) and array(xs:integer) to be disjoint,
        // so it folds the first to false and the treat as to an error (XPDY0050).
        const string f = "let $f := function() as array(xs:string) { [] } return ";
        Assert.Equal(["true"], Run(f + "$f() instance of array(xs:integer)").Select(i => i.StringValue));
        Assert.Equal(["0"], Run(f + "Q{http://www.w3.org/2005/xpath-functions/array}size($f() treat as array(xs:integer))").Select(i => i.StringValue));
        Assert.Equal(["false"], Run("let $f := function() as array(xs:string) { ['a'] } return $f() instance of array(xs:integer)").Select(i => i.StringValue));
        var e = Assert.Throws<XPathException>(() => Run("[1, 2] treat as array(xs:string)"));
        Assert.Equal("XPDY0050", e.ErrorCodeQName?.LocalPart);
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
    [InlineData("sort((xs:untypedAtomic('10'), 9))")]
    [InlineData("sort((1, 2), (), function($x) { if ($x = 1) then 'a' else 1 })")]
    public void SortingValuesThatCantBeComparedIsATypeError(string xpath)
    {
        // The reference answers leave these out: the Java's message names a Java object by its
        // identity hash code (StringValue$StringXPathComparable@...), which differs on each run.
        var e = Assert.Throws<XPathException>(() => Run(xpath));
        Assert.Equal("XPTY0004", e.ErrorCodeQName?.LocalPart);
        Assert.StartsWith("Non-comparable types found while sorting: Cannot compare xs:integer to ", e.Message, StringComparison.Ordinal);
    }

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
        x.RequiredType = Sagain.Type.BuiltInAtomicType.Integer.One();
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
        ev.StaticContext.SetRequiredContextItemType(Sagain.Type.BuiltInAtomicType.Integer);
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
            SequenceType.MakeOne(Sagain.Type.BuiltInAtomicType.Integer);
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

    // Compiles an expression with $i = 7 and $s = "abc" as variables (not constants, so the
    // compiler can't work the answer out first), and returns it with a dynamic context.
    private (XPathExpression Expression, XPathDynamicContext Context) CompileWithVariables(string xpath)
    {
        var ev = new XPathEvaluator(_config);
        var i = ev.StaticContext.DeclareVariable(NamespaceUri.Null, "i");
        var s = ev.StaticContext.DeclareVariable(NamespaceUri.Null, "s");
        var xpe = ev.CreateExpression(xpath);
        var dc = xpe.CreateDynamicContext(null);
        dc.SetVariable(i, Int64Value.MakeIntegerValue(7));
        dc.SetVariable(s, new StringValue("abc"));
        return (xpe, dc);
    }

    [Theory]
    [InlineData("subsequence(1 to $i, 2, 2147483647)")]
    [InlineData("subsequence(1 to $i, 2.0, 3e9)")]
    [InlineData("subsequence(1 to $i, 2, 2147483648)")]
    public void ASubsequenceLongerThanAnIntGoesToTheEnd(string xpath)
    {
        // SAXON-BUGS.md 26: the Java casts the end position to an int without clamping it, so
        // these are empty there.
        var (xpe, dc) = CompileWithVariables(xpath);
        Assert.Equal(["2", "3", "4", "5", "6", "7"], xpe.Evaluate(dc).Select(it => it.StringValue));
    }

    [Fact]
    public void SubstringBeforeAnEmptyStringIsEmptyWhenWantedAsAString()
    {
        // SAXON-BUGS.md 27: the Java's elaborateForString (which XSLT and XQuery use, for an
        // attribute value for example) returns the first argument when the second is empty.
        var (xpe, dc) = CompileWithVariables("substring-before($s, '')");
        var call = xpe.InternalExpression;
        Assert.IsAssignableFrom<SystemFunctionCall>(call);
        Assert.Equal("", call.MakeElaborator().ElaborateForString(true)(dc.XPathContextObject));
        var (xpe2, dc2) = CompileWithVariables("substring-before($s, 'c')");
        Assert.Equal("ab", xpe2.InternalExpression.MakeElaborator().ElaborateForString(true)(dc2.XPathContextObject));
        Assert.Equal([""], xpe.Evaluate(dc).Select(it => it.StringValue));
    }

    [Theory]
    [InlineData(-3, 6, 6)]
    [InlineData(0, 2, 2)]
    [InlineData(1, 3, 3)]
    [InlineData(-5, 100, 10)]
    [InlineData(-5, -1, 0)]
    public void ASubsequenceFromBeforeTheStartCountsOnlyItsItems(int min, int max, int expected)
    {
        // SAXON-BUGS.md 29: the Java's SubsequenceIterator.getLength counts the positions before
        // the first item too, so (1 to 10) from -3 to 6 has a length of 10 but six items there.
        // fn:subsequence and the positional filters never pass a minimum below 1.
        var iter = SubsequenceIterator.Make(new IntegerRange(1, 1, 10).Iterate(), min, max);
        Assert.True(SequenceTool.SupportsGetLength(iter));
        Assert.Equal(expected, ((ILastPositionFinder)iter).GetLength());
        var count = 0;
        while (iter.Next() is not null)
        {
            count++;
        }
        Assert.Equal(expected, count);
    }

    [Fact]
    public void AnUnknownFunctionIsAStaticError()
    {
        var e = Assert.Throws<XPathException>(() => Compile("nope(1)"));
        Assert.Equal("XPST0017", e.ErrorCodeQName?.LocalPart);
        Assert.StartsWith("Cannot find a 1-argument function named Q{http://www.w3.org/2005/xpath-functions}nope()", e.Message, StringComparison.Ordinal);
        var e2 = Assert.Throws<XPathException>(() => Compile("count()"));
        Assert.Contains("the number of arguments is wrong", e2.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/r/a castable as xs:NMTOKENS", true)]
    [InlineData("/r/a/@id castable as xs:NMTOKENS", true)]
    [InlineData("/r/c castable as xs:NMTOKENS", false)]
    [InlineData("/r/b castable as xs:NMTOKENS", false)]
    [InlineData("/r/none castable as xs:NMTOKENS?", true)]
    public void CastableToAListTypeAtomizesNodes(string xpath, bool expected)
    {
        // SAXON-BUGS.md 113: the Java fails with a ClassCastException for a node.
        var doc = Doc("<r><a id='x y'> x y</a><b>1</b><b>2</b><c>a,b</c></r>");
        Assert.Equal(expected, ((BooleanValue)Assert.Single(Run(xpath, doc))).EffectiveBooleanValue());
    }

    [Fact]
    public void TheEQNameOfXsNumericHasABrace()
    {
        // SAXON-BUGS.md 114: the Java gives Q(http://www.w3.org/2001/XMLSchema}numeric.
        Assert.Equal("Q{http://www.w3.org/2001/XMLSchema}numeric", Sagain.Type.NumericType.Instance.EQName);
    }

    [Fact]
    public void ANestedIntegerValueMadeFromAStringHasItsParts()
    {
        // SAXON-BUGS.md 123: the Java's NestedIntegerValue(String) constructor parses the string
        // and drops the result, leaving a value whose toString and compareTo throw a
        // NullPointerException. The port makes values from strings only with Parse.
        var v = NestedIntegerValue.Parse("1.2");
        Assert.Equal("1.2", v.ToString());
        Assert.True(v > NestedIntegerValue.One);
        Assert.True(v < NestedIntegerValue.Two);
    }

    [Fact]
    public void ALongIntegerStringTakesOnlyAsciiDigitsAfterOneSign()
    {
        // SAXON-BUGS.md 126: for 17 or more characters the Java's IntegerValue.stringToInteger
        // uses Long.parseLong or BigInteger, which take Arabic-Indic digits and "+-"; the Java
        // reference gives "true" and -12345678901234567 here. Shorter strings are rejected.
        var arabicIndic = "codepoints-to-string((1633 to 1641, 1632, 1633 to 1641))";
        Assert.False(((BooleanValue)Assert.Single(Run(arabicIndic + " castable as xs:integer"))).EffectiveBooleanValue());
        Assert.False(((BooleanValue)Assert.Single(Run("'+-12345678901234567' castable as xs:integer"))).EffectiveBooleanValue());
        Assert.False(((BooleanValue)Assert.Single(Run("'+-1' castable as xs:integer"))).EffectiveBooleanValue());
        Assert.Equal("-12345678901234567", Assert.Single(Run("xs:integer('-12345678901234567')")).StringValue);
        Assert.Equal("12345678901234567", Assert.Single(Run("xs:integer(' +12345678901234567 ')")).StringValue);
    }
}
