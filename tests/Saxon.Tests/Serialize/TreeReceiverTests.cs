// New in the port: tests of the port of net/sf/saxon/event/TreeReceiver.java, checked against
// the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Tests.Serialize;

public class TreeReceiverTests
{
    private readonly Configuration _config = new();

    private Builder NewBuilder() => Sagain.Om.TreeModel.TinyTree.MakeBuilder(_config.MakePipelineConfiguration());

    private INodeInfo Doc(string xml) => _config.BuildDocumentTree(new StringReader(xml), "urn:doc").RootNode;

    [Theory]
    [InlineData("json")]
    [InlineData("adaptive")]
    public void TheSequenceNormalizerForJsonOrAdaptiveWrapsAReceiverThatTakesNoItems(string method)
    {
        // Java SerializerFactory.makeSequenceNormalizer: a json or adaptive destination that
        // isn't a SequenceReceiver gets a TreeReceiver.
        var builder = NewBuilder();
        var props = new OutputProperties();
        props.SetProperty(OutputKeys.Method, method);
        var normalizer = _config.SerializerFactory.MakeSequenceNormalizer(builder, props);
        var tree = Assert.IsType<TreeReceiver>(normalizer);
        Assert.Same(builder, tree.NextReceiver);
    }

    [Fact]
    public void AdjacentAtomicValuesBecomeOneTextNodeSeparatedBySpaces()
    {
        var builder = NewBuilder();
        var tr = new TreeReceiver(builder);
        tr.Open();
        tr.StartDocument(ReceiverOption.None);
        tr.Append(Int64Value.PlusOne, Loc.None, ReceiverOption.None);
        tr.Append(new StringValue("a"), Loc.None, ReceiverOption.None);
        tr.Append(new DoubleValue(2.5), Loc.None, ReceiverOption.None);
        tr.EndDocument();
        tr.Close();
        var root = builder.CurrentRoot!;
        Assert.Equal("1 a 2.5", root.StringValue);
        var text = Assert.Single(Children(root));
        Assert.Equal(Sagain.Type.SaxonType.Text, text.NodeKind);
    }

    [Fact]
    public void AnAppendedDocumentNodeBecomesItsChildrenAndEndsTheRunOfAtomicValues()
    {
        // Java SequenceReceiver.decompose: a document node is sent as startDocument, its
        // children, endDocument; TreeReceiver passes only the outermost document on.
        var builder = NewBuilder();
        var tr = new TreeReceiver(builder);
        tr.Open();
        tr.StartDocument(ReceiverOption.None);
        tr.Append(new StringValue("x"), Loc.None, ReceiverOption.None);
        tr.Append(Doc("<a><b/></a>"), Loc.None, ReceiverOption.AllNamespaces);
        tr.Append(new StringValue("y"), Loc.None, ReceiverOption.None);
        tr.EndDocument();
        tr.Close();
        var kids = Children(builder.CurrentRoot!);
        Assert.Equal(3, kids.Count);
        Assert.Equal("x", kids[0].StringValue);
        Assert.Equal("a", kids[1].LocalPart);
        Assert.Equal("b", Children(kids[1])[0].LocalPart);
        Assert.Equal("y", kids[2].StringValue); // no space: the node came between
        Assert.Single(Children(builder.CurrentRoot!), n => n.NodeKind == Sagain.Type.SaxonType.Element);
    }

    [Fact]
    public void EmptyTextIsDropped()
    {
        var recorder = new CountingSink(_config.MakePipelineConfiguration());
        var tr = new TreeReceiver(recorder);
        tr.Characters(StringView.Of(""), Loc.None, ReceiverOption.None);
        tr.Characters(StringView.Of("t"), Loc.None, ReceiverOption.None);
        Assert.Equal(1, recorder.CharacterEvents);
    }

    [Fact]
    public void AMapCantBeAddedToATree()
    {
        var builder = NewBuilder();
        var tr = new TreeReceiver(builder);
        tr.Open();
        tr.StartDocument(ReceiverOption.None);
        var e = Assert.Throws<XPathException>(() =>
            tr.Append(Sagain.Ma.Map.EmptyMap.Instance31, Loc.None, ReceiverOption.None));
        Assert.Contains("map", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSystemIdAndPipelineArePassedOn()
    {
        var builder = NewBuilder();
        var tr = new TreeReceiver(builder) { SystemId = "urn:s" };
        Assert.Equal("urn:s", builder.SystemId);
        var pipe = _config.MakePipelineConfiguration();
        tr.PipelineConfiguration = pipe;
        Assert.Same(pipe, builder.PipelineConfiguration);
    }

    private sealed class CountingSink(PipelineConfiguration pipe) : Sink(pipe)
    {
        public int CharacterEvents { get; private set; }

        public override void Characters(UnicodeString chars, ILocation location, int properties) =>
            CharacterEvents++;
    }

    private static List<INodeInfo> Children(INodeInfo node)
    {
        var list = new List<INodeInfo>();
        var it = node.IterateChildAxis(null);
        for (var n = it.Next(); n is not null; n = it.Next())
        {
            list.Add((INodeInfo)n);
        }
        return list;
    }
}
