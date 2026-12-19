// New in the port: tests of the collations that the reference answers (XPathReferenceTests and
// JavaTextReferenceTests) can't show: the Java bugs the port doesn't keep, and the parameters
// that mean something else on .NET.

using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Sxpath;
using Sagain.Trans;

namespace Sagain.Tests.Sxpath;

public class CollationTests
{
    private const string Html = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";
    private const string Unicode = "http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive";
    private const string Uca = "http://www.w3.org/2013/collation/UCA";

    private readonly Configuration _config = new();

    private IList<IItem> Run(string xpath)
    {
        var xpe = new XPathEvaluator(_config).CreateExpression(xpath);
        return xpe.Evaluate(xpe.CreateDynamicContext(null));
    }

    // Adds a collation argument to a call.
    private static string WithCollation(string call, string collation) =>
        call.Substring(0, call.Length - 1) + $", '{collation}')";

    private string Value(string xpath) => string.Join(" ", Run(xpath).Select(i => i.StringValue));

    [Theory]
    [InlineData(Html)]
    [InlineData(Unicode)]
    public void EndsWithALongerStringIsFalse(string collation)
    {
        // SAXON-BUGS.md 44: the Java looks for the suffix at a negative offset, which throws
        // IndexOutOfBoundsException.
        Assert.Equal("false", Value($"ends-with('a', 'abc', '{collation}')"));
        Assert.Equal("true", Value($"ends-with('xABC', 'abc', '{collation}')"));
    }

    [Theory]
    [InlineData("substring-after('İxyz', 'x')", "yz")]
    [InlineData("substring-before('İxyz', 'y')", "İx")]
    [InlineData("substring-after('xİyz', 'İ')", "yz")]
    [InlineData("ends-with('xİ', 'i̇')", "true")]
    public void SubstringsAreTakenFromTheRightPlaceWhenLowerCaseIsLonger(string call, string expected)
    {
        // SAXON-BUGS.md 45: İ (U+0130) is two characters in lower case, and the Java uses the
        // offsets in the lower-case string as offsets in the original, giving "z" and "İxy".
        Assert.Equal(expected, Value(WithCollation(call, Unicode)));
    }

    [Fact]
    public void AnAlphanumericCollationOverAnUnknownCollationIsUnknown()
    {
        // SAXON-BUGS.md 46: the Java makes an AlphanumericCollator over a null base collation,
        // which throws NullPointerException when used.
        var e = Assert.Throws<XPathException>(() =>
            Run("compare('a', 'b', 'http://saxon.sf.net/collation/alphaNumeric?base=http://example.com/none')"));
        Assert.Equal("FOCH0002", e.ErrorCodeQName?.LocalPart);
        Assert.Null(_config.GetCollation(AlphanumericCollator.Prefix + "http://example.com/none"));
    }

    [Theory]
    [InlineData("compare('a', 'B')", "-1")]
    [InlineData("compare('B', 'a')", "1")]
    [InlineData("compare('abc', 'ABC')", "-1")]
    [InlineData("sort(('b', 'C', 'a', 'B'))", "a b B C")]
    public void TheUcaCollationOrdersAsJavaDoes(string call, string expected) =>
        Assert.Equal(expected, Value(WithCollation(call, Uca)));

    [Theory]
    [InlineData("?lang=sv", "z", "ö", -1)]
    [InlineData("?lang=de", "z", "ö", 1)]
    [InlineData("?strength=identical", "a", "a", 0)]
    [InlineData("?strength=primary", "resume", "résumé", 0)]
    [InlineData("?strength=secondary", "resume", "résumé", -1)]
    [InlineData("?strength=secondary", "RÉSUMÉ", "résumé", 0)]
    [InlineData("?strength=tertiary", "RÉSUMÉ", "résumé", 1)]
    public void TheUcaParametersChooseTheOrdering(string query, string a, string b, int expected)
    {
        var collator = _config.GetCollation(Uca + query)!;
        Assert.Equal(expected, Math.Sign(collator.CompareStrings(StringView.Of(a), StringView.Of(b))));
        var keyOrder = ((CollationMatchKey)collator.GetCollationKey(StringView.Of(a)))
            .CompareTo((CollationMatchKey)collator.GetCollationKey(StringView.Of(b)));
        Assert.Equal(expected, Math.Sign(keyOrder));
    }

    [Fact]
    public void SubstringsMatchAfterCharactersOutsideTheBmp()
    {
        var c = (ISubstringMatcher)_config.GetCollation(Uca + "?strength=primary")!;
        var s = StringView.Of("\U0001F600xABCy");
        Assert.Equal("\U0001F600x", c.SubstringBefore(s, StringView.Of("abc")).ToString());
        Assert.Equal("y", c.SubstringAfter(s, StringView.Of("abc")).ToString());
        Assert.True(c.Contains(s, StringView.Of("ABC")));
        Assert.False(c.Contains(s, StringView.Of("abd")));
    }

    [Fact]
    public void UpperOrLowerCaseFirstBreaksTies()
    {
        var upper = _config.GetCollation("http://saxon.sf.net/collation?case-order=upper-first")!;
        var lower = _config.GetCollation("http://saxon.sf.net/collation?case-order=lower-first")!;
        Assert.IsType<CaseFirstCollator>(upper);
        Assert.True(upper.CompareStrings(StringView.Of("Ab"), StringView.Of("ab")) < 0);
        Assert.True(lower.CompareStrings(StringView.Of("Ab"), StringView.Of("ab")) > 0);
        Assert.True(lower.CompareStrings(StringView.Of("a"), StringView.Of("b")) < 0);
    }

    [Fact]
    public void ARegisteredCollationIsFoundBeforeTheResolver()
    {
        const string uri = "http://example.com/my-collation";
        Assert.Null(_config.GetCollation(uri));
        _config.RegisterCollation(uri, Html5CaseBlindCollator.Instance);
        Assert.Equal("0", Value($"compare('abc', 'ABC', '{uri}')"));
    }

    [Fact]
    public void AResolverCanAddCollations()
    {
        _config.CollationUriResolver = new FixedResolver();
        Assert.Equal("0", Value("compare('abc', 'ABC', 'http://example.com/any')"));
        Assert.Same(CodepointCollator.Instance, _config.GetCollation(NamespaceConstant.CodepointCollationUri));
    }

    [Fact]
    public void ACollationClassIsAnError()
    {
        // Java loads the class; .NET can't (ARCHITECTURE.md).
        var e = Assert.Throws<XPathException>(() => _config.GetCollation("http://saxon.sf.net/collation?class=com.example.C"));
        Assert.StartsWith("Failed to load collation class com.example.C", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACollationCanBeMadeFromRules()
    {
        const string backwards = "http://saxon.sf.net/collation?rules=%3C%20c%20%3C%20b%20%3C%20a";
        Assert.Equal("c b a", Value($"sort(('a', 'b', 'c'), '{backwards}')"));
        var e = Assert.Throws<XPathException>(() => _config.GetCollation("http://saxon.sf.net/collation?rules=a%3Cb"));
        Assert.Equal("Invalid collation rules: missing char (=,;<&) : a<b", e.Message);
    }

    [Theory]
    [InlineData("%3C%20a%20%3C%20%27")] // "< a < '": Java's StringIndexOutOfBoundsException
    [InlineData("%3C%20a%20%3C%20%F0%9D%84%9Ea%20%3C%20b")] // "< a < 𝄞a < b": Java's ArrayIndexOutOfBoundsException
    public void RulesThatJavaFailsOnAreInvalid(string rules)
    {
        // ARCHITECTURE.md: the JDK's rule parser fails on these with exceptions that Saxon
        // doesn't catch.
        var e = Assert.Throws<XPathException>(() => _config.GetCollation("http://saxon.sf.net/collation?rules=" + rules));
        Assert.StartsWith("Invalid collation rules: ", e.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Uca + "?lang=en")]
    [InlineData("http://saxon.sf.net/collation?lang=en")]
    public void SubstringsAreCutAtCodePointsAfterCharactersOutsideTheBmp(string collation)
    {
        // SAXON-BUGS.md 158: the Java cuts at the collator's UTF-16 offsets as if they were code
        // point offsets, giving "c" and "\U0001D11E\U0001D11Eabcd" for the first two and an
        // IndexOutOfBoundsException for the third.
        Assert.Equal("bc", Value($"substring-after('\U0001D11Eabc', 'a', '{collation}')"));
        Assert.Equal("\U0001D11E\U0001D11Eab", Value($"substring-before('\U0001D11E\U0001D11Eabcd', 'c', '{collation}')"));
        Assert.Equal("", Value($"substring-after('\U0001D11E\U0001D11Eabcd', 'd', '{collation}')"));
    }

    [Theory]
    [InlineData(Uca + "?lang=en;strength=identical;normalization=yes")]
    [InlineData(Uca + "?lang=en;strength=primary;normalization=yes")]
    [InlineData("http://saxon.sf.net/collation?lang=en;decomposition=standard")]
    [InlineData("http://saxon.sf.net/collation?lang=fr;decomposition=full;strength=secondary")]
    [InlineData("http://saxon.sf.net/collation?rules=%3C%20a%20%3C%20e%20%3B%20%C3%A9%20%3C%20m%20%3C%20r%20%3C%20s%20%3C%20u")]
    public void SubstringMatchingAlwaysEndsWithACollationThatDecomposes(string collation)
    {
        // SAXON-BUGS.md 159: with a collator that decomposes, the Java loops for ever on
        // ends-with('Résumé', 'e') (and on any match that doesn't work out and starts in the
        // middle of a decomposed character).
        // On another thread, so that the test can give up waiting.
        List<string>? answers = null;
        XPathException? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                answers = Work();
            }
            catch (XPathException e)
            {
                failure = e;
            }
        })
        {
            IsBackground = true,
        };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "substring matching didn't end");
        Assert.Null(failure);
        Assert.Equal(["false", "true", "true", "true", "false"], answers);

        List<string> Work()
        {
            var first = new List<string>
            {
                Value($"ends-with('Résumé', 'e', '{collation}')"),
                Value($"ends-with('Résumé', 'é', '{collation}')"),
                Value($"contains('Résumé', 'és', '{collation}')"),
                Value($"contains('ééé', 'éé', '{collation}')"),
                Value($"ends-with('ééé', 'e', '{collation}')"),
            };
            string[] strings = ["", "e", "é", "e\u0301", "Résumé", "ééé", "éée", "eéé", "ǖǖa", "üa", "\u0301", "\u0301\u0327", "ế", "ệ", "\U0001D11Eéa", "가각", "ﬁé"];
            foreach (var a in strings)
            {
                foreach (var b in strings)
                {
                    foreach (var f in new[] { "contains", "starts-with", "ends-with", "substring-before", "substring-after" })
                    {
                        _ = Value($"{f}('{a}', '{b}', '{collation}')");
                    }
                }
            }
            return first;
        }
    }

    [Fact]
    public void AnAlphanumericCollationReadsAnyDecimalDigits()
    {
        // As Java's BigInteger does: fullwidth 10 is more than fullwidth 9.
        const string uri = "http://saxon.sf.net/collation?lang=en;alphanumeric=yes";
        Assert.Equal("1", Value($"compare('a\uFF11\uFF10', 'a\uFF19', '{uri}')"));
        Assert.Equal("0", Value($"compare('a\uFF11\uFF10', 'a10', '{uri}')"));
    }

    private sealed class FixedResolver : ICollationUriResolver
    {
        public IStringCollator? Resolve(string collationUri, Configuration config) =>
            UnicodeCaseBlindCollator.Instance;
    }
}
