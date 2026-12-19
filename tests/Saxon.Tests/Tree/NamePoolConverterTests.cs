// New in the port: tests of the port of net/sf/saxon/event/NamePoolConverter.java, and of its
// use in Sender.sendDocumentInfo, checked against the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;

namespace Sagain.Tests.Tree;

public class NamePoolConverterTests
{
    [Fact]
    public void ANodeCopiedToAnotherConfigurationKeepsItsNames()
    {
        // Each configuration has its own name pool, so the same fingerprint stands for
        // different names in each. Java Sender.sendDocumentInfo puts a NamePoolConverter on the
        // pipeline when the pools differ.
        var source = new Configuration();
        var doc = source.BuildDocumentTree(
            new StringReader("<p:a xmlns:p='urn:p' p:x='1' y='2'><b/></p:a>"), "urn:doc").RootNode;

        var target = new Configuration();
        // Give the target pool other names first, so its fingerprints don't line up by chance.
        target.NamePool.AllocateFingerprint(NamespaceUri.Of("urn:other"), "zzz");
        target.NamePool.AllocateFingerprint(NamespaceUri.Null, "qqq");
        var copy = target.BuildDocumentTree(new NodeSource(doc), new ParseOptions()).RootNode;

        var a = (INodeInfo)copy.IterateChildAxis(Sagain.Type.GNode.NodeKindType.Element).Next()!;
        Assert.Equal("urn:p", a.NamespaceUri.ToString());
        Assert.Equal("a", a.LocalPart);
        Assert.Equal("p", a.Prefix);
        Assert.Equal("1", a.GetAttributeValue(NamespaceUri.Of("urn:p"), "x"));
        Assert.Equal("2", a.GetAttributeValue(NamespaceUri.Null, "y"));
        var b = (INodeInfo)a.IterateChildAxis(Sagain.Type.GNode.NodeKindType.Element).Next()!;
        Assert.Equal("b", b.LocalPart);
        Assert.Equal(target.NamePool.AllocateFingerprint(NamespaceUri.Null, "b"), b.Fingerprint);
    }

    [Fact]
    public void ItRenamesAnElementAndItsAttributesIntoTheNewPool()
    {
        var oldPool = new NamePool();
        var newPool = new NamePool();
        newPool.AllocateFingerprint(NamespaceUri.Null, "taken");
        var config = new Configuration();
        var builder = Sagain.Om.TreeModel.TinyTree.MakeBuilder(config.MakePipelineConfiguration());
        var converter = new NamePoolConverter(builder, oldPool, newPool);
        Assert.Same(oldPool, converter.OldPool);
        Assert.Same(newPool, converter.NewPool);

        var elemName = new CodedName(oldPool.AllocateFingerprint(NamespaceUri.Of("urn:e"), "e"), "", oldPool);
        var attName = new CodedName(oldPool.AllocateFingerprint(NamespaceUri.Null, "att"), "", oldPool);
        var atts = EmptyAttributeMap.Instance.Put(new AttributeInfo(attName, Sagain.Type.BuiltInAtomicType.UntypedAtomic,
            "v", Sagain.Expr.Parser.Loc.None, ReceiverOption.None));
        var recorder = new NameRecorder(config.MakePipelineConfiguration());
        converter = new NamePoolConverter(recorder, oldPool, newPool);
        converter.StartElement(elemName, Sagain.Type.Untyped.Instance, atts, NamespaceMap.Empty, Sagain.Expr.Parser.Loc.None, ReceiverOption.None);

        var name = Assert.IsType<CodedName>(recorder.ElementName);
        Assert.Equal(newPool.AllocateFingerprint(NamespaceUri.Of("urn:e"), "e"), name.Fingerprint);
        Assert.Equal("e", name.LocalPart);
        var att = Assert.Single(recorder.Attributes!);
        Assert.Equal(newPool.AllocateFingerprint(NamespaceUri.Null, "att"), att.NodeName.Fingerprint);
        Assert.Equal("v", att.Value);
    }

    private sealed class NameRecorder(PipelineConfiguration pipe) : Sink(pipe)
    {
        public INodeName? ElementName { get; private set; }

        public IAttributeMap? Attributes { get; private set; }

        public override void StartElement(INodeName elemName, Sagain.Type.ISchemaType type, IAttributeMap attributes,
            NamespaceMap namespaces, ILocation location, int properties)
        {
            ElementName = elemName;
            Attributes = attributes;
        }
    }
}
