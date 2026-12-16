// New in the port: checks reading alphacodes back as types (AlphaCode.ToSequenceType), as SEF
// loading does. Each case was run through Saxon-HE 13.1's Java (AlphaCode.toSequenceType with a
// MinimalSchema, then fromSequenceType) and the port must give the same alphacode back.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Type;

namespace Sagain.Tests.Trace;

public class AlphaCodeTests
{
    private static readonly Configuration Config = new();

    [Theory]
    [InlineData("*", "*")]
    [InlineData("1", "1")]
    [InlineData("?A", "?A")]
    [InlineData("*AS", "*AS")]
    [InlineData("+ADI", "+ADI")]
    [InlineData("0", "0")]
    [InlineData("1AB", "1AB")]
    [InlineData("1AO", "1AO")]
    [InlineData("AS", "1AS")]
    [InlineData(@"1ASE s{a|b\sc|d\|e}", @"1ASE s{a|b\sc|d\|e}")]
    [InlineData("1AS n~NCName", "1ASNTNC")]
    [InlineData("1U m[AS,ADI]", "1U m[AS,ADI]")]
    [InlineData("1A m[AS,ADI]", "1U m[AS,ADI]")]
    [InlineData("1F a[*,1] r[1AB]", "1F r[1AB] a[*,1]")]
    [InlineData("1F a[]", "1F a[]")]
    [InlineData("1F r[1AB] a[1]", "1F r[1AB] a[1]")]
    [InlineData("1FA", "1FA")]
    [InlineData("1FA v[?AS]", "1FA v[?AS]")]
    [InlineData("1FM", "1FM")]
    [InlineData("1FM k[AS] v[*ADI]", "1FM k[AS] v[*ADI]")]
    [InlineData(@"1FM f[a,b?,c\,d] a[1AS,?ADI,*]", @"1FM a[1AS,?ADI,*] f[a,b?,c\,d]")]
    [InlineData("1N", "1N")]
    [InlineData("1NA", "1NA")]
    [InlineData("1NA nQ{}x", "1NA nQ{}x")]
    [InlineData("1NA nQ{}x c~integer", "1NA nQ{}x c~integer")]
    [InlineData("1ND", "1ND")]
    [InlineData("1ND e[1NE nQ{urn:a}r]", "1ND e[NE nQ{urn:a}r]")]
    [InlineData("1NE", "1NE")]
    [InlineData("1NE nQ{}a", "1NE nQ{}a")]
    [InlineData("1NE nQ{}a c~untyped?", "1NE nQ{}a c~untyped?")]
    [InlineData("1NE n*:a", "1NE n*:a")]
    [InlineData("1NE nQ{urn:a}*", "1NE nQ{urn:a}*")]
    [InlineData("1NE nQ{}a|Q{}b", "1NE nQ{}a|Q{}b")]
    [InlineData("1NES nQ{}a", "1NE nQ{}a")]
    [InlineData("1NN nQ{}p", "1NN nQ{}p")]
    [InlineData("1NP nQ{}pi", "1NP nQ{}pi")]
    [InlineData("1NT", "1NT")]
    [InlineData("1NC", "1NC")]
    [InlineData("1G", "1G")]
    [InlineData("1J", "1J")]
    [InlineData("1AQ", "1AQ")]
    public void ReadsAnAlphaCodeAsTheJavaDoes(string code, string expected) =>
        Assert.Equal(expected, AlphaCode.FromSequenceType(AlphaCode.ToSequenceType(code, Config)));

    // Java fails with a NullPointerException later (Configuration.getBuiltInRecordType gives null
    // in Saxon-HE, and an unknown principal gives no type); the port fails as it reads them.
    [Theory]
    [InlineData("1FM nQ{http://www.w3.org/2005/xpath-functions}random-number-generator-record")]
    [InlineData("1Z")]
    [InlineData("1F a[*")]
    [InlineData("1AQQ")]
    public void RejectsABadAlphaCode(string code) =>
        Assert.ThrowsAny<ArgumentException>(() => AlphaCode.ToSequenceType(code, Config));

    // Java: UnsupportedOperationException. Saxon 12 wrote these; Saxon 13.1 doesn't.
    [Fact]
    public void DoesNotReadACombinedNodeTest() =>
        Assert.Throws<NotSupportedException>(() => AlphaCode.ToSequenceType("1N u[NE,NT]", Config));

    [Fact]
    public void ReadsAnExternalObjectTypeAsADotNetType()
    {
        // Java: "1X njava.lang.Object", from the Java class of that name.
        var t = AlphaCode.ToItemType("1X nQ{}System.String", Config);
        Assert.Equal(typeof(string), Assert.IsType<DotNetExternalObjectType>(t).DotNetType);
    }

    [Fact]
    public void ItemTypesMustHaveCardinalityOne()
    {
        Assert.Equal(BuiltInAtomicType.String, AlphaCode.ToItemType("AS", Config));
        Assert.Throws<ArgumentException>(() => AlphaCode.ToItemType("*AS", Config));
    }
}
