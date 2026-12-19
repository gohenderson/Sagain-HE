// New in the port: checks external objects where ExternalReferenceTests doesn't reach: names of
// .NET types, type-available, the query result wrapper and fn:trace. The Java's answers for the
// wrapper and trace were checked by hand (they name the Java class where these name the .NET type).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Lib;
using Sagain.Query;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;
using NamespaceConstant = Sagain.Lib.NamespaceConstant;

namespace Sagain.Tests.Api;

public class ExternalObjectTests
{
    private readonly Processor _proc = new(false);

    public class Thing
    {
        public override string ToString() => "thing-1";
    }

    [Fact]
    public void ANestedTypeIsNamedWithAHyphen()
    {
        var t = DotNetExternalObjectType.Of(typeof(Thing));
        Assert.Same(t, DotNetExternalObjectType.Of(typeof(Thing)));
        Assert.Equal("Sagain.Tests.Api.ExternalObjectTests-Thing", t.Name);
        Assert.Equal(NamespaceConstant.DotNetType, t.TargetNamespace);
        Assert.Equal("clitype:Sagain.Tests.Api.ExternalObjectTests-Thing", t.TypeName.ToString());
        Assert.Equal("Q{http://saxon.sf.net/clitype}Sagain.Tests.Api.ExternalObjectTests-Thing", t.ToString());
        Assert.Equal("clitype:Sagain.Tests.Api.ExternalObjectTests+Thing", t.DisplayName);
        Assert.Equal(typeof(Thing), DotNetExternalObjectType.FindType(DotNetExternalObjectType.LocalNameToTypeName(t.Name)));
        Assert.Null(DotNetExternalObjectType.FindType("No.Such.Type"));
    }

    [Fact]
    public void AJavaClassOrAnUnknownDotNetTypeIsAStaticError()
    {
        var xpc = _proc.NewXPathCompiler();
        var e = Assert.Throws<SaxonApiException>(() => xpc.Compile("1 instance of Q{http://saxon.sf.net/java-type}java.lang.String"));
        Assert.Equal("XPST0051", e.ErrorCode!.LocalName);
        Assert.Contains("Unknown Java class java.lang.String", e.Message, StringComparison.Ordinal);
        e = Assert.Throws<SaxonApiException>(() => xpc.Compile("1 instance of Q{http://saxon.sf.net/clitype}No.Such"));
        Assert.Equal("XPST0051", e.ErrorCode!.LocalName);
        Assert.Contains("Unknown .NET type No.Such", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TypeAvailableKnowsDotNetTypes()
    {
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
            + "<xsl:template name='xsl:initial-template'>"
            + "<xsl:sequence select=\"type-available('Q{http://saxon.sf.net/clitype}System.String'),"
            + " type-available('Q{http://saxon.sf.net/clitype}No.Such'),"
            + " type-available('Q{http://saxon.sf.net/java-type}java.lang.String')\"/>"
            + "</xsl:template></xsl:stylesheet>";
        var tr = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        Assert.Equal("true false false", string.Join(" ", tr.CallTemplate(null).Select(i => i.StringValue)));
    }

    [Fact]
    public void TheQueryResultWrapperShowsTheType()
    {
        var node = QueryResult.Wrap(SingletonIterator.MakeIterator(new ObjectValue<Thing>(new Thing())), _proc.Implementation);
        var ser = _proc.NewSerializer();
        ser.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        var xml = ser.SerializeNodeToString(new XdmNode(node));
        // The Java: <result:external-object class="W$Thing">thing-1</result:external-object>
        Assert.Contains("<result:external-object class=\"Sagain.Tests.Api.ExternalObjectTests+Thing\">thing-1</result:external-object>",
            xml, StringComparison.Ordinal);
    }

    [Fact]
    public void TraceShowsTheType()
    {
        var c = _proc.NewXPathCompiler();
        c.DeclareVariable(new QName("t"));
        var s = c.Compile("trace($t, 'lbl')").Load();
        s.SetVariable(new QName("t"), new XdmExternalObject(new Thing()));
        var w = new StringWriter();
        s.TraceFunctionDestination = new StandardLogger(w);
        s.Evaluate();
        // The Java: lbl [1]: W$Thing = thing-1
        Assert.Equal("lbl [1]: Sagain.Tests.Api.ExternalObjectTests+Thing = thing-1", w.ToString().TrimEnd());
    }

    [Fact]
    public void ANullCannotBeWrapped()
    {
        Assert.Throws<ArgumentNullException>(() => new XdmExternalObject(null!));
        Assert.Throws<ArgumentNullException>(() => new ObjectValue<object>(null!));
    }
}
