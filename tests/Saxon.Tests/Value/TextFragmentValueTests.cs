// New in the port: tests of TextFragmentValue (net.sf.saxon.value.TextFragmentValue), checked
// against the Java reference build (TextFragmentReference).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Linked;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Tests.Value;

public class TextFragmentValueTests
{
    private readonly Configuration _config = new();

    private static string Reference(string name) =>
        File.ReadAllText(Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Value", "TextFragmentReference", name));

    private static string Id(INodeInfo node)
    {
        var sb = new StringBuilder();
        node.GenerateId(sb);
        return sb.ToString();
    }

    private static List<INodeInfo> Nodes(ISequenceIterator iter)
    {
        var list = new List<INodeInfo>();
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            list.Add((INodeInfo)item);
        }
        return list;
    }

    [Fact]
    public void AStylesheetSeesWhatTheJavaSees()
    {
        // text-fragment.xsl makes text-only temporary trees and asks about their nodes, axes,
        // identifiers and URIs; expected.txt is what the Java's Transform -it printed.
        var proc = new Processor();
        var xsl = Reference("text-fragment.xsl");
        var tr = proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), null)).Load30();
        var sw = new StringWriter();
        var serializer = proc.NewSerializer(sw);
        tr.CallTemplate(null, serializer);
        Assert.Equal(Reference("expected.txt").TrimEnd('\n').Replace("\r\n", "\n"), sw.ToString().Replace("\r\n", "\n"));
    }

    [Fact]
    public void EmptyTextMakesAChildlessDocument()
    {
        // Saxon bug 4246: no empty text node, so a linked-tree document node with no children.
        var doc = TextFragmentValue.MakeTextFragment(_config, EmptyUnicodeString.Instance, "http://example.com/base");
        var impl = Assert.IsType<DocumentImpl>(doc);
        Assert.False(impl.HasChildNodes);
        Assert.Equal("http://example.com/base", impl.BaseUri);
        Assert.Equal("http://example.com/base", impl.SystemId);
    }

    [Fact]
    public void TheDocumentHoldsOneTextNode()
    {
        var doc = TextFragmentValue.MakeTextFragment(_config, StringView.Of("abc"), "http://example.com/b");
        Assert.IsType<TextFragmentValue>(doc);
        Assert.Equal(SaxonType.Document, doc.NodeKind);
        Assert.True(doc.HasChildNodes);
        Assert.Same(Untyped.Instance, doc.SchemaType);
        Assert.Null(doc.SystemId);
        doc.SystemId = "http://example.com/doc";
        Assert.Equal("http://example.com/doc", doc.SystemId);
        Assert.Equal("http://example.com/b", doc.BaseUri);

        var children = Nodes(doc.IterateChildAxis(null));
        var text = Assert.Single(children);
        Assert.Equal(SaxonType.Text, text.NodeKind);
        Assert.Equal("abc", text.StringValue);
        Assert.Same(text, Assert.Single(Nodes(doc.IterateDescendantAxis(null))));
        Assert.Equal([doc, text], Nodes(doc.IterateDescendantOrSelfAxis(null)));
        Assert.Same(doc, text.Parent);
        Assert.Same(doc, text.Root);
        Assert.Null(text.SchemaType); // as in the Java
        Assert.Null(text.SystemId);
        Assert.Equal("http://example.com/b", text.BaseUri);

        // The text node's ancestor-or-self axis, with and without a test.
        Assert.Equal([text, doc], Nodes(text.IterateAncestorOrSelfAxis(null)));
        Assert.Equal([doc], Nodes(text.IterateAncestorOrSelfAxis(NodeKindType.Document)));
        Assert.Equal([text], Nodes(text.IterateAncestorOrSelfAxis(NodeKindType.Text)));
        Assert.Empty(Nodes(text.IterateAncestorOrSelfAxis(NodeKindType.Element)));
        Assert.Equal([doc], Nodes(text.IterateParentAxis(null)));
        Assert.Empty(Nodes(text.IterateFollowingAxis(null)));

        // The document comes first, the text after.
        Assert.Equal(0, doc.CompareOrder(doc));
        Assert.Equal(-1, doc.CompareOrder(text));
        Assert.Equal(1, text.CompareOrder(doc));

        Assert.Matches("^tt[0-9]+$", Id(doc));
        Assert.Equal(Id(doc) + "t1", Id(text));
    }

    [Fact]
    public void CopyingWritesTheText()
    {
        var doc = TextFragmentValue.MakeTextFragment(_config, StringView.Of("xyz"), null);
        var text = Nodes(doc.IterateChildAxis(null))[0];
        foreach (var node in new[] { doc, text })
        {
            var sw = new StringWriter();
            var props = new Sagain.Serialize.SerializationProperties();
            props.SetProperty("method", "text");
            var receiver = _config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw), props,
                _config.MakePipelineConfiguration());
            receiver.Open();
            node.Copy(receiver, 0, Sagain.Expr.Parser.Loc.None);
            receiver.Close();
            Assert.Equal("xyz", sw.ToString());
        }
    }
}
