// Tests for the sapling API (Saxon.Sapling), beyond those SaplingReferenceTests checks against
// the Java: immutability, the port's attribute order, sapling documents as sources, and
// argument checks.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Api;
using Saxon.Lib;
using Saxon.Sapling;
using Saxon.Type;
using static Saxon.Sapling.Saplings;

namespace Saxon.Tests.Sapling;

public class SaplingTests
{
    private static string Ser(Processor p, XdmNode node)
    {
        var ser = p.NewSerializer();
        ser.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        return ser.SerializeNodeToString(node);
    }

    [Fact]
    public void NodesAreImmutable()
    {
        var p = new Processor(false);
        var a = Elem("a");
        var a2 = a.WithAttr("x", "1").WithChild(Text("t")).WithNamespace("p", "http://p/");
        Assert.NotSame(a, a2);
        Assert.Equal("<a/>", Ser(p, a.ToXdmNode(p)));
        Assert.Equal("<a xmlns:p=\"http://p/\" x=\"1\">t</a>", Ser(p, a2.ToXdmNode(p)));
        var d = Doc();
        var d2 = d.WithChild(a2, a2);
        Assert.Equal("", Ser(p, d.ToXdmNode(p)));
        Assert.Equal("<a xmlns:p=\"http://p/\" x=\"1\">t</a><a xmlns:p=\"http://p/\" x=\"1\">t</a>", Ser(p, d2.ToXdmNode(p)));
    }

    [Fact]
    public void ABindingAlreadyThereGivesTheSameElement()
    {
        var a = Elem(new QName("p", "http://p/", "a"));
        Assert.Same(a, a.WithNamespace("p", "http://p/"));
        Assert.Same(a, a.WithNamespace("", ""));
    }

    [Fact]
    public void AttributesKeepTheOrderTheyWereAddedIn()
    {
        // The Java's order depends on identity hash codes (ARCHITECTURE.md, "Differences").
        var p = new Processor(false);
        var e = Elem("e").WithAttr("c", "1").WithAttr("a", "2").WithAttr(new QName("p", "http://p/", "z"), "3")
            .WithAttr("b", "4").WithAttr("a", "5");
        Assert.Equal("<e xmlns:p=\"http://p/\" c=\"1\" p:z=\"3\" b=\"4\" a=\"5\"/>", Ser(p, e.ToXdmNode(p)));
    }

    [Fact]
    public void NodeKindsAndValues()
    {
        Assert.Equal(SaxonType.Document, Doc().NodeKind);
        Assert.Equal(SaxonType.Element, Elem("a").NodeKind);
        Assert.Equal(SaxonType.Text, Text("t").NodeKind);
        Assert.Equal(SaxonType.Comment, Comment("c").NodeKind);
        Assert.Equal(SaxonType.ProcessingInstruction, Pi("p", "d").NodeKind);
        Assert.Equal("t", Text("t").StringValue);
        Assert.Equal("c", Comment("c").StringValue);
        Assert.Equal("p", Pi("p", "d").Name);
        Assert.Equal("d", Pi("p", "d").StringValue);
        Assert.Null(Doc().SystemId);
        Assert.Equal("http://x/d.xml", Doc("http://x/d.xml").SystemId);
        Assert.Equal("http://x/d.xml", Doc("http://x/d.xml").AsSource().SystemId);
    }

    [Fact]
    public void ConversionsGiveRegularTrees()
    {
        var p = new Processor(false);
        var config = p.UnderlyingConfiguration;
        var info = Doc("http://x/d.xml").WithChild(Elem("a").WithText("t")).ToNodeInfo(config);
        Assert.Equal(SaxonType.Document, info.NodeKind);
        Assert.Equal("http://x/d.xml", info.SystemId);
        var element = Elem("a").WithText("t").ToNodeInfo(config);
        Assert.Equal(SaxonType.Element, element.NodeKind);
        Assert.Null(element.Parent);
        Assert.Equal("<a>t</a>", Ser(p, Elem("a").WithText("t").ToXdmNode(config)));
    }

    [Fact]
    public void ADocumentCanBeSentToADestination()
    {
        var p = new Processor(false);
        var dest = new XdmDestination();
        Doc().WithChild(Elem("a").WithAttr("x", "1")).Send(p, dest);
        Assert.Equal("<a x=\"1\"/>", Ser(p, dest.XdmNode!));
    }

    [Fact]
    public void ADocumentIsASourceForATransformation()
    {
        var p = new Processor(false);
        var xslt = Doc(d => d.Elem(new QName("xsl", "http://www.w3.org/1999/XSL/Transform", "stylesheet"), s => s
            .Attr("version", "3.0")
            .Elem(new QName("xsl", "http://www.w3.org/1999/XSL/Transform", "template"), t => t
                .Attr("match", "/")
                .Elem("out", o => o.Elem(new QName("xsl", "http://www.w3.org/1999/XSL/Transform", "value-of"), v => v
                    .Attr("select", "count(//b)"))))));
        var exec = p.NewXsltCompiler().Compile(xslt.AsSource());
        var input = Doc(d => d.Elem("a", a => a.Elem("b").Elem("b", "x").Elem("c")));
        var dest = new XdmDestination();
        exec.Load30().Transform(input.AsSource(), dest);
        Assert.Equal("<out>2</out>", Ser(p, dest.XdmNode!));
    }

    [Fact]
    public void NullsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Elem((string)null!));
        Assert.Throws<ArgumentNullException>(() => Elem((QName)null!));
        Assert.Throws<ArgumentNullException>(() => Text(null!));
        Assert.Throws<ArgumentNullException>(() => Comment(null!));
        Assert.Throws<ArgumentNullException>(() => Pi(null!, "d"));
        Assert.Throws<ArgumentNullException>(() => Pi("p", null!));
        Assert.Throws<ArgumentNullException>(() => Elem("a").WithChild(null!));
        Assert.Throws<ArgumentNullException>(() => Doc().WithChild(Text("t"), null!));
    }
}
