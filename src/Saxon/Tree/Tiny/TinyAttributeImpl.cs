// Ported from net/sf/saxon/tree/tiny/TinyAttributeImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Tree.Tiny;

/// <summary>
/// An attribute node of a tiny tree; its number is its position in the tree's attribute
/// arrays. (Java <c>TinyAttributeImpl</c>.)
/// </summary>
internal sealed class TinyAttributeImpl : TinyNodeImpl
{
    /// <summary>An attribute of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The attribute's number.</param>
    public TinyAttributeImpl(TinyTree tree, int nodeNr)
        : base(tree, nodeNr)
    {
    }

    /// <summary>The parent element's system identifier; setting it does nothing.</summary>
    public override string? SystemId
    {
        get
        {
            var parent = Parent;
            return parent?.SystemId;
        }
        set { }
    }

    /// <summary>The element the attribute belongs to.</summary>
    public override TinyNodeImpl? Parent => tree.GetNode(tree.attParent[nodeNr]);

    /// <summary>The root of the parent element's tree.</summary>
    public override INodeInfo Root
    {
        get
        {
            var parent = Parent;
            // a parentless attribute doesn't happen here: those are represented by the Orphan class
            return parent is null ? this : parent.Root;
        }
    }

    /// <summary>
    /// The position in document order: just after the parent element, in the order of the
    /// element's attributes.
    /// </summary>
    protected internal override long SequenceNumber =>
        Parent!.SequenceNumber + 0x8000 + (nodeNr - tree.alpha[tree.attParent[nodeNr]]);
    // note the 0x8000 is to leave room for namespace nodes

    /// <summary><see cref="SaxonType.Attribute"/>.</summary>
    public override int NodeKind => SaxonType.Attribute;

    /// <summary>The attribute's value.</summary>
    public override UnicodeString UnicodeStringValue => StringView.Of(tree.attValue[nodeNr]).Tidy();

    /// <summary>The fingerprint of the attribute's name.</summary>
    public override int Fingerprint => tree.attCode[nodeNr] & 0xfffff;

    /// <summary>The attribute's name code (prefix code in the top bits, fingerprint below).</summary>
    public int NameCode => tree.attCode[nodeNr];

    /// <summary>The prefix of the attribute's name, or "".</summary>
    public override string Prefix
    {
        get
        {
            var code = tree.attCode[nodeNr];
            if (!NamePool.IsPrefixed(code))
            {
                return "";
            }
            return tree.prefixPool.GetPrefix(code >> 20);
        }
    }

    /// <summary>The attribute's name as a lexical QName.</summary>
    public override string DisplayName
    {
        get
        {
            var code = tree.attCode[nodeNr];
            if (code < 0)
            {
                return "";
            }
            return NamePool.IsPrefixed(code) ? Prefix + ":" + LocalPart : LocalPart;
        }
    }

    /// <summary>The local part of the attribute's name.</summary>
    public override string LocalPart => tree.NamePool.GetLocalName(tree.attCode[nodeNr]);

    /// <summary>The namespace of the attribute's name (none unless it has a prefix).</summary>
    public override NamespaceUri NamespaceUri
    {
        get
        {
            var code = tree.attCode[nodeNr];
            if (!NamePool.IsPrefixed(code))
            {
                return NamespaceUri.Null;
            }
            return tree.NamePool.GetUri(code);
        }
    }

    /// <summary>Whether the attribute's name is in a namespace.</summary>
    /// <param name="ns">The namespace.</param>
    public override bool HasUri(NamespaceUri ns)
    {
        if (ns is null)
        {
            throw new ArgumentNullException(nameof(ns));
        }
        var code = tree.attCode[nodeNr];
        if (!NamePool.IsPrefixed(code))
        {
            return ns.IsEmpty;
        }
        return NamePool.GetStructuredQName(code)!.HasUri(ns);
    }

    /// <summary>The attribute's type annotation (xs:untypedAtomic if it has none).</summary>
    public override ISchemaType? SchemaType =>
        tree.attType is null ? BuiltInAtomicType.UntypedAtomic : tree.GetAttributeType(nodeNr);

    /// <summary>The attribute's typed value.</summary>
    /// <exception cref="Trans.XPathException">The attribute has no typed value.</exception>
    public override IAtomicSequence Atomize() => tree.GetTypedValueOfAttribute(this, nodeNr);

    /// <summary>Appends the parent element's generated ID, "a" and the attribute's name code.</summary>
    /// <param name="buffer">The buffer.</param>
    public override void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        Parent!.GenerateId(buffer);
        buffer.Append('a');
        buffer.Append(tree.attCode[nodeNr]);
        // we previously used the attribute name. But this breaks the requirement that the
        // result of generate-id consists entirely of alphanumeric ASCII characters
    }

    /// <summary>Throws: an attribute can't be copied to a receiver on its own.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy.</param>
    /// <param name="location">The location.</param>
    /// <exception cref="ArgumentException">Always.</exception>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        throw new ArgumentException("copy() applied to attribute node");

    /// <summary>The parent element's line number.</summary>
    public override int LineNumber => Parent!.LineNumber;

    /// <summary>The parent element's column number.</summary>
    public override int ColumnNumber => Parent!.ColumnNumber;

    /// <summary>Whether the attribute has the is-id property.</summary>
    public override bool IsId => tree.IsIdAttribute(nodeNr);

    /// <summary>Whether the attribute has the is-idref property.</summary>
    public override bool IsIdref => tree.IsIdrefAttribute(nodeNr);

    /// <summary>False.</summary>
    public override bool IsNilled => false;

    /// <summary>Whether the attribute got its value from a default in a DTD or schema.</summary>
    public bool IsDefaultedAttribute => tree.IsDefaultedAttribute(nodeNr);

    /// <summary>A hash code from the document number and attribute number.</summary>
    public override int GetHashCode() => ((int)(tree.DocumentNumber & 0x3ff) << 20) ^ nodeNr ^ (7 << 17);

    /// <summary>Whether <paramref name="obj"/> is the same node.</summary>
    /// <param name="obj">The other object.</param>
    public override bool Equals(object? obj) => base.Equals(obj);
}
