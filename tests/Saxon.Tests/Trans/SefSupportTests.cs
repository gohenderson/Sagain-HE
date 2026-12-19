// New in the port: tests of the pieces the SEF loader (PackageLoaderHE) uses beyond the loader
// itself, each checked against the Java method it ports.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Str;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Trans;

public class SefSupportTests
{
    [Theory]
    [InlineData("SC")]
    [InlineData("SS")]
    [InlineData("DC")]
    [InlineData("DS")]
    [InlineData("FF")]
    [InlineData("TC")]
    [InlineData("TC+W")]
    [InlineData("SC+W")]
    public void BuiltInRuleSetCodesRoundTrip(string code) =>
        Assert.Equal(code, Mode.GetCodeForBuiltInRuleSet(Mode.GetBuiltInRuleSetForCode(code, SequenceType.AnySequence, true)));

    [Fact]
    public void BuiltInRuleSetsCopyNamespacesAsAsked()
    {
        Assert.NotSame(Mode.GetBuiltInRuleSetForCode("SC", SequenceType.AnySequence, true),
                       Mode.GetBuiltInRuleSetForCode("SC", SequenceType.AnySequence, false));
        Assert.Same(Mode.GetBuiltInRuleSetForCode("TC", SequenceType.AnySequence, true),
                    Mode.GetBuiltInRuleSetForCode("TC", SequenceType.AnySequence, false));
    }

    [Fact]
    public void UnknownAndXslt40RuleSetCodesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Mode.GetBuiltInRuleSetForCode("XX", SequenceType.AnySequence, true));
        // XSLT 4.0's shallow-copy-all and a mode's result type aren't ported (Saxon-PE)
        Assert.Throws<NotSupportedException>(() => Mode.GetBuiltInRuleSetForCode("CA", SequenceType.AnySequence, true));
        Assert.Throws<NotSupportedException>(() => Mode.GetBuiltInRuleSetForCode("TC+C", SequenceType.AnySequence, true));
    }

    [Fact]
    public void PromotingConvertersAreTheJavas()
    {
        var rules = new Configuration().ConversionRules;
        Assert.IsType<Converter.PromoterToDouble>(TypeChecker.MakePromotingConverter(BuiltInAtomicType.Decimal, StandardNames.XsDouble, rules, false));
        Assert.IsType<Converter.PromoterToFloat>(TypeChecker.MakePromotingConverter(BuiltInAtomicType.Decimal, StandardNames.XsFloat, rules, false));
        Assert.IsType<Converter.PromoterToString>(TypeChecker.MakePromotingConverter(BuiltInAtomicType.AnyUri, StandardNames.XsString, rules, false));
        // XPath 4.0's promotions only with allow40
        Assert.Null(TypeChecker.MakePromotingConverter(BuiltInAtomicType.String, StandardNames.XsAnyUri, rules, false));
        Assert.IsType<Converter.PromoterToAnyUri>(TypeChecker.MakePromotingConverter(BuiltInAtomicType.String, StandardNames.XsAnyUri, rules, true));
        Assert.IsType<Converter.PromoterToHexBinary>(TypeChecker.MakePromotingConverter(BuiltInAtomicType.Base64Binary, StandardNames.XsHexBinary, rules, true));
        Assert.IsType<Converter.PromoterToBase64Binary>(TypeChecker.MakePromotingConverter(BuiltInAtomicType.HexBinary, StandardNames.XsBase64Binary, rules, true));
        Assert.Null(TypeChecker.MakePromotingConverter(BuiltInAtomicType.Decimal, StandardNames.XsInteger, rules, true));
    }

    [Fact]
    public void TheUntypedRejectorFailsOnUntypedValuesOnly()
    {
        var config = new Configuration();
        var exp = UntypedSequenceConverter.MakeUntypedSequenceRejector(config, new StringLiteral("x"), BuiltInAtomicType.QName);
        var converter = exp.Converter!;
        var failure = Assert.IsType<ValidationFailure>(converter.Convert(StringValue.MakeUntypedAtomic(StringView.Of("a"))));
        Assert.Equal("XPTY0117", failure.ErrorCode);
        Assert.Contains("is not allowed", failure.Message, StringComparison.Ordinal);
        // other values pass as they are
        var s = new StringValue("a");
        Assert.Same(s, converter.Convert(s));
        exp = UntypedSequenceConverter.MakeUntypedSequenceRejector(config, new StringLiteral("x"), BuiltInAtomicType.Integer);
        Assert.Equal("XPTY0004", Assert.IsType<ValidationFailure>(exp.Converter!.Convert(StringValue.MakeUntypedAtomic(StringView.Of("1")))).ErrorCode);
    }

    [Fact]
    public void AnItemTypeParsesOnItsOwn()
    {
        var config = new Configuration();
        var env = new IndependentContext(config);
        // as in the Java, the caller (the SEF loader) supplies the QName parser
        var parser = new XPathParser(env) { QNameParser = new QNameParser(env.NamespaceResolver) };
        Assert.Same(BuiltInAtomicType.Integer, parser.ParseItemType("xs:integer", env));
        Assert.Equal("element(Q{}a)", parser.ParseItemType("element(a)", env).ToString());
        var e = Assert.Throws<XPathException>(() => parser.ParseItemType("xs:integer+", env));
        Assert.Contains("beyond end of ItemType", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SystemFunctionsImportTheAttributesTheyExport()
    {
        var config = new Configuration();
        var rsc = new RetainedStaticContext(config);
        var max = (Minimax)SystemFunction.MakeFunction("max", rsc, 1);
        Assert.False(max.IgnoreNaN);
        max.ImportAttributes(new Dictionary<string, string> { ["flags"] = "i" });
        Assert.True(max.IgnoreNaN);
        var compare = (CollatingFunctionFixed)SystemFunction.MakeFunction("compare", rsc, 2);
        compare.ImportAttributes(new Dictionary<string, string> { ["collation"] = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive" });
        Assert.Equal("http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive", compare.CollationName);
        // a function that exports nothing ignores them
        SystemFunction.MakeFunction("count", rsc, 1).ImportAttributes(new Dictionary<string, string> { ["flags"] = "i" });
    }

    [Theory]
    [InlineData("")]
    [InlineData("P")]
    [InlineData("C")]
    [InlineData("PC")]
    [InlineData("PCV")]
    public void InheritanceFlagsRoundTrip(string flags)
    {
        var elem = new Sagain.Expr.Instruct.ComputedElement(new StringLiteral("e"), null, null, Sagain.Lib.Validation.Preserve, true, false);
        elem.SetInheritanceFlags(flags);
        Assert.Equal(string.Concat(flags.Where(c => c != 'V')) + "V", elem.InheritanceFlags);
    }
}
