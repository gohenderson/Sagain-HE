// Ported from net/sf/saxon/om/NodeInfo.java (its default methods) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Linq;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// The Java <c>NodeInfo</c> interface's default methods, for implementations of
/// <see cref="INodeInfo"/> to call (.NET Framework has no default interface methods). The
/// defaults of the interfaces it extends are in <see cref="GNodeDefaults"/> and
/// <see cref="ItemDefaults"/>; the location's defaults are a public id of null and line and
/// column numbers of -1.
/// </summary>
internal static class NodeInfoDefaults
{
    /// <summary>The tree's configuration.</summary>
    /// <param name="node">The node.</param>
    public static Configuration Configuration(INodeInfo node) => Check(node).TreeInfo.Configuration;

    /// <summary>The node's name, from its prefix, namespace and local part.</summary>
    /// <param name="node">The node.</param>
    public static StructuredQName QName(INodeInfo node) =>
        new(Check(node).Prefix, node.NamespaceUri, node.LocalPart);

    /// <summary>The namespace of the node's name as a string.</summary>
    /// <param name="node">The node.</param>
    public static string Uri(INodeInfo node) => Check(node).NamespaceUri.ToString();

    /// <summary>
    /// xs:untypedAtomic for an attribute, xs:untyped for a document or element, otherwise null.
    /// </summary>
    /// <param name="node">The node.</param>
    public static ISchemaType? SchemaType(INodeInfo node) => Check(node).NodeKind switch
    {
        SaxonType.Attribute => BuiltInAtomicType.UntypedAtomic,
        SaxonType.Document or SaxonType.Element => Untyped.Instance,
        _ => null,
    };

    /// <summary>The children, from the child axis.</summary>
    /// <param name="node">The node.</param>
    public static IEnumerable<INodeInfo> Children(INodeInfo node) =>
        Check(node).IterateChildAxis(null).AsEnumerable().Cast<INodeInfo>();

    /// <summary>The children that satisfy a predicate, from the child axis.</summary>
    /// <param name="node">The node.</param>
    /// <param name="filter">The condition.</param>
    public static IEnumerable<INodeInfo> Children(INodeInfo node, INodePredicate filter) =>
        Check(node).IterateChildAxis(filter).AsEnumerable().Cast<INodeInfo>();

    /// <summary>An element's attributes, built from its attribute axis; empty for other kinds.</summary>
    /// <param name="node">The node.</param>
    public static IAttributeMap Attributes(INodeInfo node)
    {
        IAttributeMap atts = EmptyAttributeMap.Instance;
        if (Check(node).NodeKind == SaxonType.Element)
        {
            using var iter = node.IterateAttributeAxis(AnyGNode.Instance);
            INodeInfo? attr;
            while ((attr = (INodeInfo?)iter.Next()) is not null)
            {
                atts = atts.Put(new AttributeInfo(NameOfNode.MakeName(attr), (ISimpleType)attr.SchemaType!,
                    attr.StringValue, Loc.None, ReceiverOption.None));
            }
        }
        return atts;
    }

    /// <summary>Copies a node to a receiver with the generic <see cref="Navigator.Copy(INodeInfo, Event.IReceiver, int, Sagain.Api.ILocation)"/>.</summary>
    /// <param name="node">The node.</param>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy, as <see cref="CopyOptions"/> flags.</param>
    /// <param name="location">The location to give the copied nodes.</param>
    public static void Copy(INodeInfo node, IReceiver receiver, int copyOptions, Sagain.Api.ILocation location) =>
        Navigator.Copy(node, receiver, copyOptions, location);

    /// <summary>
    /// A short description for messages: <c>&lt;name/&gt;</c>, <c>@name</c>,
    /// <c>text("…")</c> and so on.
    /// </summary>
    /// <param name="node">The node.</param>
    public static string ToShortString(INodeInfo node)
    {
        switch (Check(node).NodeKind)
        {
            case SaxonType.Document:
                return "document-node()";
            case SaxonType.Element:
                return "<" + node.DisplayName + "/>";
            case SaxonType.Attribute:
                return "@" + node.DisplayName;
            case SaxonType.Text:
                return "text(\"" + Err.Truncate30(node.UnicodeStringValue) + "\")";
            case SaxonType.Comment:
                return "<!--" + Err.Truncate30(node.UnicodeStringValue) + "-->";
            case SaxonType.ProcessingInstruction:
                return "<?" + node.DisplayName + "?>";
            case SaxonType.Namespace:
                var prefix = node.LocalPart;
                return "xmlns" + (prefix.Length == 0 ? "" : ":" + prefix) + "=\"" + node.UnicodeStringValue + '"';
            default:
                return "";
        }
    }

    /// <summary>
    /// Sends the node to a receiver as a document: a document node's content, or an element
    /// wrapped in a document. (Java <c>deliver</c>: a Java node is an <c>ActiveSource</c>.)
    /// </summary>
    /// <param name="node">The node: a document or element node.</param>
    /// <param name="receiver">The receiver.</param>
    /// <param name="options">The parse options, which aren't used.</param>
    /// <exception cref="XPathException">The receiver fails.</exception>
    public static void Deliver(INodeInfo node, IReceiver receiver, Lib.ParseOptions? options) =>
        Sender.SendDocumentInfo(Check(node), receiver, new Loc(node.SystemId, -1, -1));

    /// <summary>
    /// A source for the node, for any method that takes a <see cref="Lib.Source"/>. (Java
    /// <c>asActiveSource</c>.)
    /// </summary>
    /// <param name="node">The node: a document or element node.</param>
    public static Lib.Source AsActiveSource(INodeInfo node) => new NodeSource(Check(node));

    private static INodeInfo Check(INodeInfo node) => node ?? throw new ArgumentNullException(nameof(node));
}
