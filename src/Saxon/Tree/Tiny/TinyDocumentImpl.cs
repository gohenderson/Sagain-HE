// Ported from net/sf/saxon/tree/tiny/TinyDocumentImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The document node of a tiny tree, always node number 0. (Java <c>TinyDocumentImpl</c>.)
/// </summary>
/// <remarks>
/// It keeps, for each element name asked for on the descendant axis, the list of elements
/// with that name.
/// </remarks>
internal sealed class TinyDocumentImpl : TinyParentNodeImpl
{
    private readonly object _lock = new();
    private Dictionary<int, List<INodeInfo>>? _elementList;
    private string? _baseUri;

    /// <summary>The document node of a tree.</summary>
    /// <param name="tree">The tree.</param>
    public TinyDocumentImpl(TinyTree tree)
        : base(tree, 0)
    {
    }

    /// <summary>This node (Java <c>getRootNode()</c>).</summary>
    public INodeInfo RootNode => this;

    /// <summary>The system identifier of the document.</summary>
    public override string? SystemId
    {
        get => tree.GetSystemId(nodeNr);
        set => tree.SetSystemId(nodeNr, value);
    }

    /// <summary>The base URI: as set, or else the system identifier. (Setting it is Java's <c>setBaseURI</c>.)</summary>
    public override string? BaseUri => _baseUri ?? SystemId;

    /// <summary>Sets the base URI of the document (Java <c>setBaseURI</c>).</summary>
    /// <param name="uri">The base URI.</param>
    public void SetBaseUri(string? uri) => _baseUri = uri;

    /// <summary>0.</summary>
    public override int LineNumber => 0;

    /// <summary>Whether any node in the tree has a type annotation.</summary>
    public bool IsTyped => tree.typeArray is not null;

    /// <summary><see cref="SaxonType.Document"/>.</summary>
    public override int NodeKind => SaxonType.Document;

    /// <summary>Null: a document node has no parent.</summary>
    public override TinyNodeImpl? Parent => null;

    /// <summary>This node.</summary>
    public override INodeInfo Root => this;

    /// <summary>
    /// The descendants that satisfy the predicate; elements of one name come from a list kept
    /// for that name.
    /// </summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public override ISequenceIterator IterateDescendantAxis(INodePredicate? predicate)
    {
        if (predicate is INamedXNodePredicate fpTest)
        {
            var fingerprint = fpTest.RequiredFingerprint;
            if (fingerprint != -1 && fpTest.NodeKind == SaxonType.Element)
            {
                var all = GetAllElements(fingerprint);
                return fpTest.IsFingerprintSufficient ? all : Navigator.Filter(all, predicate);
            }
        }
        return base.IterateDescendantAxis(predicate);
    }

    /// <summary>None.</summary>
    /// <param name="predicate">The condition.</param>
    public override ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

    /// <summary>This node, if it satisfies the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public override ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) =>
        Navigator.FilteredSingleton(this, predicate);

    /// <summary>Appends "d" and the document number.</summary>
    /// <param name="buffer">The buffer.</param>
    public override void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        buffer.Append('d');
        buffer.Append(TreeInfo.DocumentNumber);
    }

    /// <summary>The string value, as xs:untypedAtomic.</summary>
    public override IAtomicSequence Atomize() => Sagain.Value.StringValue.MakeUntypedAtomic(UnicodeStringValue);

    /// <summary>The elements of the document with a name, in document order.</summary>
    internal ISequenceIterator GetAllElements(int fingerprint)
    {
        List<INodeInfo>? list;
        lock (_lock)
        {
            _elementList ??= new Dictionary<int, List<INodeInfo>>(20);
            if (!_elementList.TryGetValue(fingerprint, out list))
            {
                list = MakeElementList(fingerprint);
                _elementList[fingerprint] = list;
            }
        }
        return new ListIterator<INodeInfo>(list);
    }

    /// <summary>Makes the list of the elements of the document with a name, in document order.</summary>
    internal List<INodeInfo> MakeElementList(int fingerprint)
    {
        var size = tree.NumberOfNodes / 20;
        if (size > 100)
        {
            size = 100;
        }
        if (size < 20)
        {
            size = 20;
        }
        var list = new List<INodeInfo>(size);
        var i = nodeNr + 1;
        // (the Java stops at the end of the arrays by catching ArrayIndexOutOfBoundsException)
        while (i < tree.depth.Length && tree.depth[i] != 0)
        {
            var kind = tree.nodeKind[i];
            if ((kind & 0x0f) == SaxonType.Element && (tree.nameCode[i] & 0xfffff) == fingerprint)
            {
                list.Add(tree.GetNode(i));
            }
            i++;
        }
        list.TrimExcess();
        return list;
    }

    /// <summary>
    /// The document's type annotation: xs:untyped if its element children are untyped,
    /// otherwise xs:anyType.
    /// </summary>
    public override ISchemaType? SchemaType
    {
        get
        {
            using var children = IterateChildAxis(NodeKindType.Element);
            var node = (INodeInfo?)children.Next();
            if (node is null || ReferenceEquals(node.SchemaType, Untyped.Instance))
            {
                return Untyped.Instance;
            }
            return AnyType.Instance;
        }
    }

    /// <summary>Copies the document to a receiver, with its unparsed entities.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy, as <see cref="CopyOptions"/> flags.</param>
    /// <param name="location">The location to give the copied nodes.</param>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.StartDocument(CopyOptions.GetStartDocumentProperties(copyOptions));

        // output any unparsed entities

        if (tree.entityTable is not null)
        {
            foreach (var entry in tree.entityTable)
            {
                var name = entry.Key;
                var details = entry.Value;
                var systemId = details[0];
                var publicId = details[1];
                receiver.SetUnparsedEntity(name, systemId, publicId);
            }
        }

        // output the children

        using (var children = IterateChildAxis(null))
        {
            for (INodeInfo? child; (child = (INodeInfo?)children.Next()) is not null;)
            {
                child.Copy(receiver, copyOptions, location);
            }
        }

        receiver.EndDocument();
    }

    /// <summary>Logs the size of the tree: its nodes, characters and attributes.</summary>
    /// <param name="logger">Where to write.</param>
    public void ShowSize(Lib.Logger logger) => tree.ShowSize(logger);

    /// <summary>The document number, as the hash code.</summary>
    public override int GetHashCode() => (int)tree.DocumentNumber;

    /// <summary>Whether <paramref name="obj"/> is the same node.</summary>
    /// <param name="obj">The other object.</param>
    public override bool Equals(object? obj) => base.Equals(obj);
}
