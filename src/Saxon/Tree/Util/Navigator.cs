// Ported from net/sf/saxon/tree/util/Navigator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Tree.Tiny;
using Sagain.Tree.Wrapper;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Tree.Util;

/// <summary>
/// Navigation that works on any tree model, built from the parent, child and sibling axes:
/// the axis iterators the <see cref="IGNode"/> defaults use, document order, paths and
/// numbering. (Java <c>Navigator</c>.)
/// </summary>
/// <remarks>
/// <para>Not ported: <c>ChildrenAsIterable</c> and its <c>iterator</c>, which
/// <see cref="NodeInfoDefaults.Children(INodeInfo)"/> replaces, and <c>getNodeTestForPattern</c>,
/// which nothing in Saxon-HE calls.</para>
/// <para>
/// The filtering iterators close the iterator they filter when they're disposed; the Java's
/// don't. <see cref="GetBaseUri(INodeInfo)"/> resolves a relative <c>xml:base</c> with
/// <see cref="JavaUri"/>, which follows <c>java.net.URI</c>.
/// </para>
/// </remarks>
internal static class Navigator
{
    /// <summary>
    /// The base URI of a node (an element or processing instruction): from its
    /// <c>xml:base</c> attribute, resolved against its parent's base URI, or else from the
    /// external entity it's in, or else its parent's.
    /// </summary>
    /// <param name="node">The node.</param>
    public static string? GetBaseUri(INodeInfo node) =>
        GetBaseUri(node, n =>
        {
            var parent = (INodeInfo?)n.Parent;
            return parent is null || parent.SystemId != n.SystemId;
        });

    /// <summary>
    /// The base URI of a node, with a test for whether a node is the outermost element of an
    /// external entity (whose base URI is then the entity's URI).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="isTopElementWithinEntity">The test for the outermost element of an entity.</param>
    public static string? GetBaseUri(INodeInfo node, Predicate<INodeInfo> isTopElementWithinEntity)
    {
        StackGuard.Check(StackGuard.TreeTooDeep);
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (isTopElementWithinEntity is null)
        {
            throw new ArgumentNullException(nameof(isTopElementWithinEntity));
        }
        var xmlBase = node is TinyElementImpl tiny
            ? tiny.GetAttributeValue(StandardNames.XmlBase)
            : node.GetAttributeValue(NamespaceUri.Xml, "base");
        if (xmlBase is not null)
        {
            JavaUri baseUri;
            try
            {
                baseUri = new JavaUri(xmlBase);
                if (baseUri.IsAbsolute)
                {
                    return xmlBase;
                }
                var parentNode = (INodeInfo?)node.Parent;
                if (parentNode is null)
                {
                    // We have a parentless element with a relative xml:base attribute.
                    // See for example test XQTS fn-base-uri-10 and base-uri-27
                    var base2 = new JavaUri(node.SystemId!);
                    var resolved = xmlBase.Length == 0 ? base2 : base2.Resolve(baseUri);
                    return resolved.ToString();
                }
                var startSysId = node.SystemId;
                if (startSysId is null)
                {
                    return null;
                }
                // (The Java also works out here whether the node is the top of its entity, and
                // doesn't use the answer.)
                var baseOfParent = new JavaUri((isTopElementWithinEntity(node) ? startSysId : parentNode.BaseUri)!);
                baseUri = xmlBase.Length == 0 ? baseOfParent : baseOfParent.Resolve(baseUri);
            }
            catch (FormatException)
            {
                // xml:base is an invalid URI. Just return it as is: the operation that needs the
                // base URI will probably fail as a result.
                return xmlBase;
            }
            return baseUri.ToString();
        }
        var startSystemId = node.SystemId;
        var parent = (INodeInfo?)node.Parent;
        if (parent is null)
        {
            return startSystemId;
        }
        if (startSystemId is not null)
        {
            var parentSystemId = parent.SystemId;
            if (startSystemId != parentSystemId)
            {
                // We're at an entity/transclusion boundary; "this" is the base URI
                return startSystemId;
            }
        }
        return parent.BaseUri;
    }

    /// <summary>
    /// Copies a node to a receiver, as tree events: the generic copy for tree models that
    /// have no faster one (Java <c>copy(NodeInfo, Receiver, int, Location)</c>).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy, as <see cref="CopyOptions"/> flags.</param>
    /// <param name="location">The location to give the copied nodes.</param>
    /// <exception cref="ArgumentException">The node is an attribute.</exception>
    public static void Copy(INodeInfo node, IReceiver receiver, int copyOptions, Sagain.Api.ILocation location)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        // The copy recurses once for each level of the tree
        Trans.StackGuard.Check(Trans.StackGuard.TreeTooDeep);
        switch (node.NodeKind)
        {
            case SaxonType.Document:
                {
                    receiver.StartDocument(CopyOptions.GetStartDocumentProperties(copyOptions));
                    using var children = node.IterateChildAxis(null);
                    for (INodeInfo? child; (child = (INodeInfo?)children.Next()) is not null;)
                    {
                        child.Copy(receiver, copyOptions, location);
                    }
                    receiver.EndDocument();
                    break;
                }
            case SaxonType.Element:
                {
                    var annotation = (copyOptions & CopyOptions.TypeAnnotations) != 0 ? node.SchemaType! : Untyped.Instance;
                    var elementName = NameOfNode.MakeName(node);
                    NamespaceMap nsMap;
                    if (CopyOptions.Includes(copyOptions, CopyOptions.AllNamespaces))
                    {
                        nsMap = node.AllNamespaces!;
                    }
                    else
                    {
                        // Bug #5861 - we need to ensure the namespaces used in element and
                        // attribute names are declared
                        if (elementName.Prefix.Length == 0 && elementName.HasUri(NamespaceUri.Null))
                        {
                            nsMap = NamespaceMap.Empty; // Bug 6866
                        }
                        else
                        {
                            nsMap = NamespaceMap.Of(elementName.Prefix, elementName.NamespaceUri);
                        }
                        foreach (var att in node.Attributes())
                        {
                            var attName = att.NodeName;
                            if (attName.Prefix.Length != 0)
                            {
                                nsMap = nsMap.Put(attName.Prefix, attName.NamespaceUri);
                            }
                        }
                    }
                    receiver.StartElement(elementName, annotation, node.Attributes(), nsMap, location,
                        ReceiverOption.BequeathInheritedNamespacesOnly | ReceiverOption.NamespaceOk);

                    // output the children
                    using (var children = node.IterateChildAxis(null))
                    {
                        for (INodeInfo? child; (child = (INodeInfo?)children.Next()) is not null;)
                        {
                            child.Copy(receiver, copyOptions, location);
                        }
                    }

                    // finally the end tag
                    receiver.EndElement();
                    return;
                }
            case SaxonType.Attribute:
                throw new ArgumentException("Cannot copy attribute to Receiver", nameof(node));
            case SaxonType.Text:
                {
                    var value = node.UnicodeStringValue;
                    if (value.Length != 0)
                    {
                        // zero-length text nodes can arise from external model wrappers
                        receiver.Characters(value, location, ReceiverOption.None);
                    }
                    return;
                }
            case SaxonType.Comment:
                receiver.Comment(node.UnicodeStringValue, location, ReceiverOption.None);
                return;
            case SaxonType.ProcessingInstruction:
                receiver.ProcessingInstruction(node.LocalPart, node.UnicodeStringValue, location, ReceiverOption.None);
                return;
            case SaxonType.Namespace:
                throw new ArgumentException("Cannot copy namespace to Receiver", nameof(node));
            default:
                break;
        }
    }

    /// <summary>
    /// Copies a node to an outputter, as tree events: the generic copy for tree models that
    /// have no faster one (Java <c>copy(NodeInfo, Outputter, int, Location)</c>).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="output">The outputter.</param>
    /// <param name="copyOptions">What to copy, as <see cref="CopyOptions"/> flags.</param>
    /// <param name="location">The location of the instruction that asked for the copy.</param>
    public static void Copy(INodeInfo node, IOutputter output, int copyOptions, Sagain.Api.ILocation location)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        // The copy recurses once for each level of the tree
        Trans.StackGuard.Check(Trans.StackGuard.TreeTooDeep);
        var keepTypes = (copyOptions & CopyOptions.TypeAnnotations) != 0;
        switch (node.NodeKind)
        {
            case SaxonType.Document:
                {
                    output.StartDocument(CopyOptions.GetStartDocumentProperties(copyOptions));
                    using var children = node.IterateChildAxis(null);
                    for (INodeInfo? child; (child = (INodeInfo?)children.Next()) is not null;)
                    {
                        Copy(child, output, copyOptions, location);
                    }
                    output.EndDocument();
                    break;
                }
            case SaxonType.Element:
                {
                    var annotation = keepTypes ? node.SchemaType! : Untyped.Instance;
                    output.StartElement(NameOfNode.MakeName(node), annotation,
                        location, ReceiverOption.DisinheritNamespaces | ReceiverOption.NamespaceOk);
                    if ((copyOptions & CopyOptions.AllNamespaces) != 0)
                    {
                        foreach (var ns in node.AllNamespaces!)
                        {
                            output.DeclareNamespace(ns.Prefix, ns.NamespaceUri, ReceiverOption.None);
                        }
                    }
                    foreach (var attr in node.Attributes())
                    {
                        var attType = keepTypes ? attr.Type : BuiltInAtomicType.UntypedAtomic;
                        output.Attribute(attr.NodeName, attType, attr.Value, attr.Location, attr.Properties);
                    }

                    // output the children
                    using (var children = node.IterateChildAxis(null))
                    {
                        for (INodeInfo? child; (child = (INodeInfo?)children.Next()) is not null;)
                        {
                            Copy(child, output, copyOptions, location);
                        }
                    }

                    // finally the end tag
                    output.EndElement();
                    return;
                }
            case SaxonType.Attribute:
                {
                    var attType = keepTypes ? (ISimpleType)node.SchemaType! : BuiltInAtomicType.UntypedAtomic;
                    output.Attribute(NameOfNode.MakeName(node), attType, node.StringValue, location, ReceiverOption.None);
                    return;
                }
            case SaxonType.Text:
                {
                    var value = node.UnicodeStringValue;
                    if (value.Length != 0)
                    {
                        // zero-length text nodes can arise from external model wrappers
                        output.Characters(value, location, ReceiverOption.None);
                    }
                    return;
                }
            case SaxonType.Comment:
                output.Comment(node.UnicodeStringValue, location, ReceiverOption.None);
                return;
            case SaxonType.ProcessingInstruction:
                output.ProcessingInstruction(node.LocalPart, node.UnicodeStringValue, location, ReceiverOption.None);
                return;
            case SaxonType.Namespace:
                output.DeclareNamespace(node.LocalPart, NamespaceUri.Of(node.StringValue), ReceiverOption.None);
                return;
            default:
                break;
        }
    }

    /// <summary>The value of an attribute of an element, or null (the element's own <see cref="INodeInfo.GetAttributeValue"/>).</summary>
    /// <param name="element">The element.</param>
    /// <param name="uri">The attribute's namespace.</param>
    /// <param name="localName">The attribute's local name.</param>
    public static string? GetAttributeValue(INodeInfo element, NamespaceUri uri, string localName) =>
        (element ?? throw new ArgumentNullException(nameof(element))).GetAttributeValue(uri, localName);

    /// <summary>
    /// The value of an attribute on the element or its nearest ancestor that has it (as for
    /// <c>xml:lang</c>), or null if none has.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="uri">The attribute's namespace.</param>
    /// <param name="localName">The attribute's local name.</param>
    public static string? GetInheritedAttributeValue(INodeInfo element, NamespaceUri uri, string localName)
    {
        var node = element;
        while (node is not null)
        {
            var value = node.GetAttributeValue(uri, localName);
            if (value is null)
            {
                node = (INodeInfo?)node.Parent;
            }
            else
            {
                return value;
            }
        }
        return null;
    }

    /// <summary>The node's name, or null if its local part is null.</summary>
    /// <param name="node">The node.</param>
    public static StructuredQName? GetNodeName(INodeInfo node)
    {
        if ((node ?? throw new ArgumentNullException(nameof(node))).LocalPart is not null)
        {
            return new StructuredQName(node.Prefix, node.NamespaceUri, node.LocalPart);
        }
        return null;
    }

    /// <summary>The first element child of the tree's root, or null.</summary>
    /// <param name="doc">The tree.</param>
    public static INodeInfo? GetOutermostElement(ITreeInfo doc)
    {
        using var iter = (doc ?? throw new ArgumentNullException(nameof(doc))).RootNode.IterateChildAxis(NodeKindType.Element);
        return (INodeInfo?)iter.Next();
    }

    /// <summary>
    /// A path to the node as an XPath expression, such as <c>/a/b[2]/@c</c>, for messages.
    /// </summary>
    /// <param name="node">The node, or null for "".</param>
    public static string GetPath(INodeInfo? node) => GetPath(node, null);

    /// <summary>
    /// A path to the node as an XPath expression, such as <c>/a/b[2]/@c</c>, for messages: with
    /// lexical QNames as in the source document, and each element's position among its siblings
    /// unless the node is streamed.
    /// </summary>
    /// <param name="node">The node, or null for "".</param>
    /// <param name="context">The dynamic context, or null; with one, the controller remembers the
    /// numbers, as <see cref="GetNumberSimple(INodeInfo, Expr.IXPathContext?)"/> does.</param>
    public static string GetPath(INodeInfo? node, Expr.IXPathContext? context)
    {
        if (node is null)
        {
            return "";
        }
        string pre;
        var streamed = node.Configuration.IsStreamedNode(node);
        var parent = (INodeInfo?)node.Parent;
        switch (node.NodeKind)
        {
            case SaxonType.Document:
                return "/";
            case SaxonType.Element:
                if (parent is null)
                {
                    return node.DisplayName;
                }
                pre = GetPath(parent, context);
                if (pre == "/")
                {
                    return '/' + node.DisplayName;
                }
                return pre + '/' + node.DisplayName + (streamed ? "" : "[" + Number(node, context) + "]");
            case SaxonType.Attribute:
                return GetPath(parent, context) + "/@" + node.DisplayName;
            case SaxonType.Text:
                pre = GetPath(parent, context);
                return (pre == "/" ? "" : pre) + "/text()" + (streamed ? "" : "[" + Number(node, context) + "]");
            case SaxonType.Comment:
                pre = GetPath(parent, context);
                return (pre == "/" ? "" : pre) + "/comment()" + (streamed ? "" : "[" + Number(node, context) + "]");
            case SaxonType.ProcessingInstruction:
                pre = GetPath(parent, context);
                return (pre == "/" ? "" : pre) + "/processing-instruction()" + (streamed ? "" : "[" + Number(node, context) + "]");
            case SaxonType.Namespace:
                var test = node.LocalPart;
                if (test.Length == 0)
                {
                    // The default namespace: a node test that selects unnamed nodes only. (The
                    // Java leaves out a closing parenthesis: SAXON-BUGS.md.)
                    test = "*[not(local-name())]";
                }
                return GetPath(parent, context) + "/namespace::" + test;
            default:
                return "";
        }
    }

    private static string Number(INodeInfo node, Expr.IXPathContext? context) =>
        GetNumberSimple(node, context).ToString(CultureInfo.InvariantCulture);

    /// <summary>The path from the root to the node as an <see cref="AbsolutePath"/>.</summary>
    /// <param name="node">The node.</param>
    public static AbsolutePath GetAbsolutePath(INodeInfo node)
    {
        var streamed = (node ?? throw new ArgumentNullException(nameof(node))).Configuration.IsStreamedNode(node);
        var path = new List<PathElement>();
        var sysId = node.SystemId;
        INodeInfo? n = node;
        while (n is not null && n.NodeKind != SaxonType.Document)
        {
            path.Add(new PathElement(n.NodeKind, NameOfNode.MakeName(n), streamed ? -1 : GetNumberSimple(n)));
            n = (INodeInfo?)n.Parent;
        }
        path.Reverse();
        return new AbsolutePath(path) { SystemId = sysId };
    }

    /// <summary>
    /// Whether two nodes have the same name: the same fingerprint if both have one, otherwise
    /// the same local part and namespace.
    /// </summary>
    /// <param name="n1">One node.</param>
    /// <param name="n2">The other.</param>
    public static bool HaveSameName(INodeInfo n1, INodeInfo n2)
    {
        if (n1 is null)
        {
            throw new ArgumentNullException(nameof(n1));
        }
        if (n2 is null)
        {
            throw new ArgumentNullException(nameof(n2));
        }
        if (n1.HasFingerprint && n2.HasFingerprint)
        {
            return n1.Fingerprint == n2.Fingerprint;
        }
        return n1.LocalPart == n2.LocalPart && n1.NamespaceUri.Equals(n2.NamespaceUri);
    }

    /// <summary>
    /// The node's position, from 1, among its preceding siblings of the same kind and name,
    /// as <c>xsl:number</c> with no attributes counts it. (Java <c>getNumberSimple</c> with no
    /// dynamic context, so without the controller's remembered numbers.)
    /// </summary>
    /// <param name="node">The node.</param>
    public static int GetNumberSimple(INodeInfo node) => GetNumberSimple(node, null);

    /// <summary>
    /// The node's position, from 1, among its preceding siblings of the same kind and name,
    /// as <c>xsl:number</c> with no attributes counts it. With a dynamic context, the
    /// controller remembers the last number, to speed up numbering the following siblings.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="context">The dynamic context, or null.</param>
    public static int GetNumberSimple(INodeInfo node, Expr.IXPathContext? context)
    {
        INodePredicate same;
        var kind = (node ?? throw new ArgumentNullException(nameof(node))).NodeKind;
        if (node.LocalPart.Length == 0)
        {
            same = NodeKindType.Of(kind);
        }
        else
        {
            same = new PortableNamedXNodeType(kind, node.QName);
        }
        var controller = context?.Controller;
        using var preceding = node.IteratePrecedingSiblingAxis(same);
        var i = 1;
        while (preceding.Next() is INodeInfo prev)
        {
            if (controller is not null)
            {
                var memo = controller.GetRememberedNumber(prev);
                if (memo > 0)
                {
                    memo += i;
                    controller.SetRememberedNumber(node, memo);
                    return memo;
                }
            }
            i++;
        }
        controller?.SetRememberedNumber(node, i);
        return i;
    }

    /// <summary>
    /// The number <c>xsl:number level="single"</c> gives a node: the position among its
    /// preceding siblings that match <paramref name="count"/> of the first node, the node itself
    /// or an ancestor, that matches it, within the nearest ancestor that matches
    /// <paramref name="from"/>; 0 if there is none.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="count">The count pattern, or null for nodes of the same kind and name.</param>
    /// <param name="from">The from pattern, or null.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">Matching a pattern failed.</exception>
    public static int GetNumberSingle(INodeInfo node, MatchPattern? count, MatchPattern? from, Expr.IXPathContext context)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (count is null && from is null)
        {
            return GetNumberSimple(node, context);
        }
        var knownToMatch = false;
        INodePredicate countTest;
        if (count is null)
        {
            countTest = NodePredicateLambda.Of(n => node.QName.Equals(((INodeInfo)n).QName));
            knownToMatch = true;
        }
        else
        {
            countTest = NodePredicateLambda.Of(n => count.Matches(n, context));
        }
        var target = node;
        // code changed in 9.5 to fix issue described in spec bug 9840
        if (!knownToMatch)
        {
            while (true)
            {
                if (countTest.Test(target))
                {
                    if (from is null)
                    {
                        break;
                    }
                    // see whether there is an ancestor node that matches the from pattern
                    var anc = target;
                    while (!from.MatchesItem(anc, context))
                    {
                        anc = (INodeInfo?)anc.Parent;
                        if (anc is null)
                        {
                            // there's no ancestor that matches the "from" pattern
                            return 0;
                        }
                    }
                    // we've found the node to be counted
                    break;
                }
                if (from is not null && from.MatchesItem(target, context))
                {
                    // if we find something that matches "from" before we find something that matches "count", exit
                    return 0;
                }
                target = (INodeInfo?)target.Parent;
                if (target is null)
                {
                    // found the root before finding a match on either "count" or "from"
                    return 0;
                }
            }
        }
        // we've found the ancestor to count from
        using var preceding = target.IteratePrecedingSiblingAxis(countTest);
        var i = 1;
        while (preceding.Next() is not null)
        {
            i++;
        }
        return i;
    }

    /// <summary>
    /// The number <c>xsl:number level="any"</c> gives a node: how many nodes matching
    /// <paramref name="count"/> precede it or are its ancestors (or itself), since the last node
    /// matching <paramref name="from"/>. Without a from pattern or variables in the patterns,
    /// the controller remembers the last node numbered by the instruction and its number.
    /// </summary>
    /// <param name="inst">The instruction (its location is the key for the remembered number).</param>
    /// <param name="node">The node.</param>
    /// <param name="count">The count pattern, or null for nodes of the same name.</param>
    /// <param name="from">The from pattern, or null.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="hasVariablesInPatterns">Whether the patterns use variables.</param>
    /// <exception cref="Trans.XPathException">Matching a pattern failed.</exception>
    public static int GetNumberAny(Expr.Expression inst, INodeInfo node, MatchPattern? count, MatchPattern? from,
                                   Expr.IXPathContext context, bool hasVariablesInPatterns)
    {
        if (inst is null)
        {
            throw new ArgumentNullException(nameof(inst));
        }
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        INodeInfo? memoNode = null;
        var memoNumber = 0;
        var controller = (context ?? throw new ArgumentNullException(nameof(context))).Controller!;
        var memoise = !hasVariablesInPatterns && from is null;
        if (memoise && controller.GetUserData(inst.Location, "xsl:number") is object[] memo)
        {
            memoNode = (INodeInfo)memo[0];
            memoNumber = (int)memo[1];
        }
        var num = 0;
        INodePredicate countTest;
        if (count is null)
        {
            if (node.HasFingerprint)
            {
                var reqFp = node.Fingerprint;
                countTest = NodePredicateLambda.Of(n => reqFp == ((INodeInfo)n).Fingerprint);
            }
            else
            {
                var req = node.QName;
                countTest = NodePredicateLambda.Of(n => req.Equals(((INodeInfo)n).QName));
            }
            num = 1;
        }
        else
        {
            countTest = NodePredicateLambda.Of(n => count.Matches(n, context));
            if (count.MatchesItem(node, context))
            {
                num = 1;
            }
        }
        // We use a special axis invented for the purpose: the union of the preceding and
        // ancestor axes, but in reverse document order.
        // Pass part of the filtering down to the axis iterator if possible.
        INodePredicate filter;
        if (from is null)
        {
            filter = countTest;
        }
        else if (from.UType == UType.Element && (count is null || count.UType == UType.Element))
        {
            filter = NodeKindType.Element;
        }
        else
        {
            filter = AnyXNodeType.Instance;
        }
        if (from is not null && from.MatchesItem(node, context))
        {
            return num;
        }
        using (var preceding = IteratePrecedingOrAncestorAxis(node, filter))
        {
            while (preceding.Next() is INodeInfo prev)
            {
                if (countTest.Test(prev))
                {
                    if (num == 1 && prev.Equals(memoNode))
                    {
                        num = memoNumber + 1;
                        break;
                    }
                    num++;
                }
                if (from is not null && from.MatchesItem(prev, context))
                {
                    break;
                }
            }
        }
        if (memoise)
        {
            controller.SetUserData(inst.Location, "xsl:number", new object[] { node, num });
        }
        return num;
    }

    /// <summary>
    /// The numbers <c>xsl:number level="multiple"</c> gives a node: for the node and each
    /// ancestor that matches <paramref name="count"/>, outermost first and up to the nearest
    /// that matches <paramref name="from"/>, its number among its siblings.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="count">The count pattern, or null for nodes of the same name.</param>
    /// <param name="from">The from pattern, or null.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">Matching a pattern failed.</exception>
    public static IList<long> GetNumberMulti(INodeInfo node, MatchPattern? count, MatchPattern? from, Expr.IXPathContext context)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        var v = new List<long>(5);
        INodePredicate countTest = count is null
            ? NodePredicateLambda.Of(n => node.QName.Equals(((INodeInfo)n).QName))
            : NodePredicateLambda.Of(n => count.Matches(n, context));
        INodeInfo? curr = node;
        while (true)
        {
            if (countTest.Test(curr))
            {
                var num = GetNumberSingle(curr, count, null, context);
                v.Insert(0, num);
            }
            if (from is not null && from.MatchesItem(curr, context))
            {
                break;
            }
            curr = (INodeInfo?)curr.Parent;
            if (curr is null)
            {
                break;
            }
        }
        return v;
    }

    // Each node kind's category, which orders siblings: namespaces, then attributes, then
    // children.
    private static readonly int[] NodeCategories =
    [
        -1, // 0 = not used
        3, // 1 = element
        2, // 2 = attribute
        3, // 3 = text
        -1, -1, -1, // 4, 5, 6 = not used
        3, // 7 = processing-instruction
        3, // 8 = comment
        0, // 9 = document
        -1, -1, -1, // 10, 11, 12 = not used
        1, // 13 = namespace
    ];

    /// <summary>
    /// The document order of two nodes in the same tree, from their positions among their
    /// siblings: negative if the first comes first, 0 if they're the same node, positive if
    /// the second comes first.
    /// </summary>
    /// <param name="first">One node.</param>
    /// <param name="second">The other.</param>
    /// <exception cref="InvalidOperationException">The nodes aren't in the same tree.</exception>
    public static int CompareOrder(ISiblingCountingNode first, ISiblingCountingNode second)
    {
        if (first is null)
        {
            throw new ArgumentNullException(nameof(first));
        }
        if (second is null)
        {
            throw new ArgumentNullException(nameof(second));
        }
        if (first.Equals(second))
        {
            return 0;
        }
        var firstParent = first.Parent;
        if (firstParent is null)
        {
            return -1;
        }
        var secondParent = second.Parent;
        if (secondParent is null)
        {
            return +1;
        }
        if (firstParent.Equals(secondParent))
        {
            var cat1 = NodeCategories[first.NodeKind];
            var cat2 = NodeCategories[second.NodeKind];
            return cat1 == cat2 ? first.SiblingPosition - second.SiblingPosition : cat1 - cat2;
        }
        var depth1 = 0;
        var depth2 = 0;
        IGNode? p1 = first;
        IGNode? p2 = second;
        while (p1 is not null)
        {
            depth1++;
            p1 = p1.Parent;
        }
        while (p2 is not null)
        {
            depth2++;
            p2 = p2.Parent;
        }
        p1 = first;
        while (depth1 > depth2)
        {
            p1 = p1!.Parent;
            if (p1!.Equals(second))
            {
                return +1;
            }
            depth1--;
        }
        p2 = second;
        while (depth2 > depth1)
        {
            p2 = p2!.Parent;
            if (p2!.Equals(first))
            {
                return -1;
            }
            depth2--;
        }
        while (true)
        {
            var par1 = p1!.Parent;
            var par2 = p2!.Parent;
            if (par1 is null || par2 is null)
            {
                throw new InvalidOperationException("Node order comparison - internal error");
            }
            if (par1.Equals(par2))
            {
                if (p1.NodeKind == SaxonType.Attribute && p2.NodeKind != SaxonType.Attribute)
                {
                    return -1; // attributes first
                }
                if (p1.NodeKind != SaxonType.Attribute && p2.NodeKind == SaxonType.Attribute)
                {
                    return +1; // attributes first
                }
                return ((ISiblingCountingNode)p1).SiblingPosition - ((ISiblingCountingNode)p2).SiblingPosition;
            }
            p1 = par1;
            p2 = par2;
        }
    }

    /// <summary>
    /// Where the second node is relative to the first, as an axis number:
    /// <see cref="AxisInfo.Self"/>, <see cref="AxisInfo.Ancestor"/> (the second is an
    /// ancestor... see remarks), <see cref="AxisInfo.Descendant"/>,
    /// <see cref="AxisInfo.Preceding"/> or <see cref="AxisInfo.Following"/>.
    /// </summary>
    /// <remarks>
    /// As in the Java, <see cref="AxisInfo.Ancestor"/> means the first node is an ancestor of
    /// the second, and <see cref="AxisInfo.Descendant"/> that it's a descendant;
    /// <see cref="AxisInfo.Preceding"/> means the first comes before the second.
    /// </remarks>
    /// <param name="first">One node (not an attribute or namespace).</param>
    /// <param name="second">The other (not an attribute or namespace).</param>
    /// <exception cref="NotSupportedException">Either node is an attribute or namespace.</exception>
    public static int ComparePosition(IGNode first, IGNode second)
    {
        if (first is null)
        {
            throw new ArgumentNullException(nameof(first));
        }
        if (second is null)
        {
            throw new ArgumentNullException(nameof(second));
        }
        if (first.NodeKind is SaxonType.Attribute or SaxonType.Namespace ||
            second.NodeKind is SaxonType.Attribute or SaxonType.Namespace)
        {
            throw new NotSupportedException();
        }
        if (first.Equals(second))
        {
            return AxisInfo.Self;
        }
        var firstParent = first.Parent;
        if (firstParent is null)
        {
            return AxisInfo.Ancestor;
        }
        var secondParent = second.Parent;
        if (secondParent is null)
        {
            return AxisInfo.Descendant;
        }
        if (firstParent.Equals(secondParent))
        {
            return first.CompareOrder(second) < 0 ? AxisInfo.Preceding : AxisInfo.Following;
        }
        var depth1 = 0;
        var depth2 = 0;
        IGNode? p1 = first;
        IGNode? p2 = second;
        while (p1 is not null)
        {
            depth1++;
            p1 = p1.Parent;
        }
        while (p2 is not null)
        {
            depth2++;
            p2 = p2.Parent;
        }
        p1 = first;
        while (depth1 > depth2)
        {
            p1 = p1!.Parent;
            if (p1!.Equals(second))
            {
                return AxisInfo.Descendant;
            }
            depth1--;
        }
        p2 = second;
        while (depth2 > depth1)
        {
            p2 = p2!.Parent;
            if (p2!.Equals(first))
            {
                return AxisInfo.Ancestor;
            }
            depth2--;
        }
        return first.CompareOrder(second) < 0 ? AxisInfo.Preceding : AxisInfo.Following;
    }

    /// <summary>
    /// Appends a key that sorts in document order as a string: the node's sibling positions
    /// from the root down, each as an <see cref="AlphaKey"/>, with "A" before an attribute's.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="sb">Where to append the key.</param>
    /// <param name="addDocNr">Whether to start with "w" and the document number.</param>
    public static void AppendSequentialKey(ISiblingCountingNode node, StringBuilder sb, bool addDocNr)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (sb is null)
        {
            throw new ArgumentNullException(nameof(sb));
        }
        if (addDocNr)
        {
            sb.Append('w');
            sb.Append(((INodeInfo)node).TreeInfo.DocumentNumber.ToString(CultureInfo.InvariantCulture));
        }
        if (node.NodeKind != SaxonType.Document)
        {
            var parent = node.Parent;
            if (parent is not null)
            {
                AppendSequentialKey((ISiblingCountingNode)parent, sb, false);
            }
            if (node.NodeKind == SaxonType.Attribute)
            {
                sb.Append('A');
            }
        }
        sb.Append(AlphaKey(node.SiblingPosition));
    }

    /// <summary>
    /// A string that sorts like the number: a letter for the number of digits, then the
    /// digits ("b5", "c10", "d100"; "a" for anything below 1).
    /// </summary>
    /// <param name="value">The number.</param>
    public static string AlphaKey(int value)
    {
        if (value < 1)
        {
            return "a";
        }
        var digits = value.ToString(CultureInfo.InvariantCulture);
        // b for 1 digit, c for 2, ... k for 10.
        return (char)('a' + digits.Length) + digits;
    }

    /// <summary>Whether <paramref name="a"/> is <paramref name="d"/> or one of its ancestors.</summary>
    /// <param name="a">The possible ancestor.</param>
    /// <param name="d">The possible descendant.</param>
    public static bool IsAncestorOrSelf(IGNode a, IGNode d)
    {
        if (a is null)
        {
            throw new ArgumentNullException(nameof(a));
        }
        var k = a.NodeKind;
        if (a is INodeInfo && k != SaxonType.Element && k != SaxonType.Document)
        {
            return a.Equals(d);
        }
        // Fast path for the TinyTree implementation
        if (a is TinyNodeImpl tinyA)
        {
            if (d is TinyNodeImpl tinyD)
            {
                return tinyA.IsAncestorOrSelf(tinyD);
            }
            else if (d is TinyTextualElement.TinyTextualElementText)
            {
                return a.Equals(d) || IsAncestorOrSelf(a, d.Parent!);
            }
            else if (d.NodeKind == SaxonType.Namespace)
            {
                // fall through
            }
            else if (d is VirtualCopy)
            {
                // fall through
            }
            else
            {
                return false;
            }
        }
        var p = d;
        while (p is not null)
        {
            if (a.Equals(p))
            {
                return true;
            }
            p = p.Parent;
        }
        return false;
    }

    /// <summary>
    /// A function that tests the nodes of an array-held tree (the tiny tree) by number, for a
    /// predicate; the function is false for the tree's internal parent-pointer entries.
    /// </summary>
    /// <param name="predicate">The predicate, or null for none.</param>
    /// <param name="tree">The tree.</param>
    public static Predicate<int> GetNumberedNodeMatcher(INodePredicate? predicate, INodeVectorTree tree)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }
        if (predicate is null || ReferenceEquals(predicate, AnyGNode.Instance))
        {
            return nodeNr => tree.NodeKindArray[nodeNr] != SaxonType.ParentPointer;
        }
        if (predicate is INodeVectorMatchMaker maker)
        {
            return maker.GetMatcher(tree);
        }
        return nodeNr => tree.NodeKindArray[nodeNr] != SaxonType.ParentPointer && predicate.Test(tree.GetNode(nodeNr));
    }

    /// <summary>The kinds of node a predicate can match: a node test's UType, or every XML node kind.</summary>
    /// <param name="predicate">The predicate.</param>
    public static UType GetPotentialNodeKinds(INodePredicate predicate) =>
        predicate is INodeTest test ? test.UType : UType.XNode;

    /// <summary>An iterator over the node if it isn't null and satisfies the test, otherwise an empty one.</summary>
    /// <param name="node">The node, or null.</param>
    /// <param name="nodeTest">The test, or null for none.</param>
    public static ISequenceIterator FilteredSingleton(IGNode? node, INodePredicate? nodeTest)
    {
        if (node is not null && (nodeTest is null || nodeTest.Test(node)))
        {
            return new SingletonIterator(node);
        }
        return EmptyIterator.Instance;
    }

    /// <summary>
    /// An "or-self" axis: the origin, if it satisfies the predicate, followed by the nodes of
    /// <paramref name="iter"/>.
    /// </summary>
    /// <param name="origin">The starting node.</param>
    /// <param name="iter">The axis without the starting node.</param>
    /// <param name="predicate">The condition, or null for none.</param>
    public static ISequenceIterator OrSelf(IGNode origin, ISequenceIterator iter, INodePredicate? predicate)
    {
        if (ReferenceEquals(iter, EmptyIterator.Instance))
        {
            return FilteredSingleton(origin, predicate);
        }
        if (predicate is null || predicate.Test(origin))
        {
            return new PrependIterator(origin, iter);
        }
        return iter;
    }

    /// <summary>The nodes on an axis, by axis number, that satisfy a predicate.</summary>
    /// <param name="origin">The starting node.</param>
    /// <param name="axisNumber">The axis number (not <see cref="AxisInfo.PrecedingOrAncestor"/>).</param>
    /// <param name="predicate">The condition, or null for none.</param>
    /// <exception cref="ArgumentException">The axis number isn't one of these.</exception>
    public static ISequenceIterator IterateAxis(IGNode origin, int axisNumber, INodePredicate? predicate)
    {
        if (origin is null)
        {
            throw new ArgumentNullException(nameof(origin));
        }
        predicate ??= AnyGNode.Instance;
        return axisNumber switch
        {
            AxisInfo.Ancestor => origin.IterateAncestorAxis(predicate),
            AxisInfo.AncestorOrSelf => origin.IterateAncestorOrSelfAxis(predicate),
            AxisInfo.Attribute => origin.IterateAttributeAxis(predicate),
            AxisInfo.Child => origin.IterateChildAxis(predicate),
            AxisInfo.Descendant => origin.IterateDescendantAxis(predicate),
            AxisInfo.DescendantOrSelf => origin.IterateDescendantOrSelfAxis(predicate),
            AxisInfo.Following => origin.IterateFollowingAxis(predicate),
            AxisInfo.FollowingOrSelf => origin.IterateFollowingOrSelfAxis(predicate),
            AxisInfo.FollowingSibling => origin.IterateFollowingSiblingAxis(predicate),
            AxisInfo.FollowingSiblingOrSelf => origin.IterateFollowingSiblingOrSelfAxis(predicate),
            AxisInfo.Namespace => origin.IterateNamespaceAxis(predicate),
            AxisInfo.Parent => origin.IterateParentAxis(predicate),
            AxisInfo.Preceding => origin.IteratePrecedingAxis(predicate),
            AxisInfo.PrecedingOrSelf => origin.IteratePrecedingOrSelfAxis(predicate),
            AxisInfo.PrecedingSibling => origin.IteratePrecedingSiblingAxis(predicate),
            AxisInfo.PrecedingSiblingOrSelf => origin.IteratePrecedingSiblingOrSelfAxis(predicate),
            AxisInfo.Self => origin.IterateSelfAxis(predicate),
            _ => throw new ArgumentException("Unknown axis number " + axisNumber, nameof(axisNumber)),
        };
    }

    /// <summary>
    /// The node's position, from 1, among its siblings that pass a test, counting no further
    /// than <paramref name="max"/> + 1.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="nodeTest">The test.</param>
    /// <param name="max">Where to stop counting.</param>
    public static int GetSiblingPosition(INodeInfo node, INodeTest nodeTest, int max)
    {
        if (node is ISiblingCountingNode scn && ReferenceEquals(nodeTest, AnyXNodeType.Instance))
        {
            return scn.SiblingPosition;
        }
        using var prev = (node ?? throw new ArgumentNullException(nameof(node))).IteratePrecedingSiblingAxis(nodeTest);
        var count = 1;
        while (prev.Next() is not null)
        {
            if (++count > max)
            {
                return count;
            }
        }
        return count;
    }

    /// <summary>The nodes of <paramref name="base"/> that satisfy a predicate (all of them for null or <see cref="AnyGNode"/>).</summary>
    /// <param name="base">The nodes.</param>
    /// <param name="predicate">The condition, or null for none.</param>
    public static ISequenceIterator Filter(ISequenceIterator @base, INodePredicate? predicate)
    {
        if (predicate is null || ReferenceEquals(predicate, AnyGNode.Instance))
        {
            return @base;
        }
        return new AxisFilter(@base, predicate);
    }

    private sealed class AxisFilter(ISequenceIterator @base, INodePredicate predicate) : ISequenceIterator
    {
        private readonly ISequenceIterator _base = @base ?? throw new ArgumentNullException(nameof(@base));

        public IItem? Next()
        {
            while (true)
            {
                var next = (IGNode?)_base.Next();
                if (next is null)
                {
                    return null;
                }
                if (predicate.Test(next))
                {
                    return next;
                }
            }
        }

        public void Dispose() => _base.Dispose();
    }

    /// <summary>An iterator that leaves out zero-length text nodes from another.</summary>
    /// <param name="base">The nodes.</param>
    public sealed class EmptyTextFilter(ISequenceIterator @base) : ISequenceIterator
    {
        private readonly ISequenceIterator _base = @base ?? throw new ArgumentNullException(nameof(@base));

        /// <summary>The next node that isn't an empty text node, or null at the end.</summary>
        public IItem? Next()
        {
            while (true)
            {
                var next = (INodeInfo?)_base.Next();
                if (next is null)
                {
                    return null;
                }
                if (!(next.NodeKind == SaxonType.Text && next.UnicodeStringValue.IsEmpty))
                {
                    return next;
                }
            }
        }

        /// <summary>Closes the other iterator.</summary>
        public void Dispose() => _base.Dispose();
    }

    /// <summary>The ancestors of a node, nearest first, optionally starting with the node.</summary>
    public sealed class AncestorIterator : ISequenceIterator
    {
        private readonly bool _includeSelf;
        private bool _atStart;
        private IGNode? _current;

        /// <summary>An iterator over the ancestors of <paramref name="start"/>.</summary>
        /// <param name="start">The node.</param>
        /// <param name="includeSelf">Whether to start with the node itself.</param>
        public AncestorIterator(IGNode start, bool includeSelf)
        {
            _includeSelf = includeSelf;
            _current = start ?? throw new ArgumentNullException(nameof(start));
            _atStart = true;
        }

        /// <summary>The next node, or null at the end.</summary>
        public IItem? Next()
        {
            if (_atStart)
            {
                _atStart = false;
                if (_includeSelf)
                {
                    return _current;
                }
            }
            return _current = _current?.Parent;
        }

        /// <summary>Does nothing: there's nothing to close.</summary>
        public void Dispose()
        {
        }
    }

    /// <summary>
    /// The descendants of a node, found by walking its child axis, in document order or in
    /// reverse, optionally with the node.
    /// </summary>
    public sealed class DescendantIterator : ISequenceIterator
    {
        private ISequenceIterator? _children;
        private DescendantIterator? _descendants;
        private readonly IGNode _start;
        private readonly bool _includeSelf;
        private readonly bool _forwards;
        private bool _atEnd;

        /// <summary>An iterator over the descendants of <paramref name="start"/>.</summary>
        /// <param name="start">The node.</param>
        /// <param name="includeSelf">Whether to include the node itself (first going forwards, last going backwards).</param>
        /// <param name="forwards">True for document order, false for reverse document order.</param>
        public DescendantIterator(IGNode start, bool includeSelf, bool forwards)
        {
            _start = start ?? throw new ArgumentNullException(nameof(start));
            _includeSelf = includeSelf;
            _forwards = forwards;
        }

        /// <summary>The next node, or null at the end.</summary>
        public IItem? Next()
        {
            while (true)
            {
                if (_descendants is not null)
                {
                    var nextd = _descendants.Next();
                    if (nextd is not null)
                    {
                        return nextd;
                    }
                    _descendants = null;
                }
                if (_children is not null)
                {
                    var n = (IGNode?)_children.Next();
                    if (n is not null)
                    {
                        if (!n.HasChildNodes)
                        {
                            return n;
                        }
                        if (_forwards)
                        {
                            _descendants = new DescendantIterator(n, false, true);
                            return n;
                        }
                        _descendants = new DescendantIterator(n, true, false);
                        continue;
                    }
                    if (_forwards || !_includeSelf)
                    {
                        return null;
                    }
                    _atEnd = true;
                    _children = null;
                    return _start;
                }
                if (_atEnd)
                {
                    return null;
                }
                if (_start.HasChildNodes)
                {
                    _children = _start.IterateChildAxis(AnyGNode.Instance);
                    if (!_forwards)
                    {
                        _children = Reverse.GetReverseIterator(_children);
                    }
                }
                else
                {
                    _children = EmptyIterator.Instance;
                }
                if (_forwards && _includeSelf)
                {
                    return _start;
                }
            }
        }

        /// <summary>Closes the iterators in use.</summary>
        public void Dispose()
        {
            _descendants?.Dispose();
            _children?.Dispose();
        }
    }

    /// <summary>The following axis of a node, from its ancestors' following siblings and their descendants.</summary>
    public sealed class FollowingIterator : ISequenceIterator
    {
        private readonly AncestorIterator _ancestorEnum;
        private ISequenceIterator? _siblingEnum;
        private DescendantIterator? _descendEnum;

        /// <summary>An iterator over the following axis of <paramref name="start"/>.</summary>
        /// <param name="start">The node.</param>
        public FollowingIterator(IGNode start)
        {
            _ancestorEnum = new AncestorIterator(start, false);
            switch (start.NodeKind)
            {
                case SaxonType.Element:
                case SaxonType.Text:
                case SaxonType.Comment:
                case SaxonType.ProcessingInstruction:
                case SaxonType.JNode:
                    _siblingEnum = start.IterateFollowingSiblingAxis(AnyGNode.Instance);
                    break;
                case SaxonType.Attribute:
                case SaxonType.Namespace:
                    var parent = (INodeInfo?)start.Parent;
                    _siblingEnum = parent is null ? EmptyIterator.Instance : parent.IterateChildAxis(AnyGNode.Instance);
                    break;
                default:
                    _siblingEnum = EmptyIterator.Instance;
                    break;
            }
        }

        /// <summary>The next node, or null at the end.</summary>
        public IItem? Next()
        {
            while (true)
            {
                if (_descendEnum is not null)
                {
                    var nextd = _descendEnum.Next();
                    if (nextd is not null)
                    {
                        return nextd;
                    }
                    _descendEnum = null;
                }
                if (_siblingEnum is not null)
                {
                    var nexts = (IGNode?)_siblingEnum.Next();
                    if (nexts is not null)
                    {
                        _descendEnum = nexts.HasChildNodes ? new DescendantIterator(nexts, false, true) : null;
                        return nexts;
                    }
                    _descendEnum = null;
                    _siblingEnum = null;
                }
                var nexta = (IGNode?)_ancestorEnum.Next();
                if (nexta is null)
                {
                    return null;
                }
                _siblingEnum = nexta.NodeKind == SaxonType.Document
                    ? EmptyIterator.Instance
                    : nexta.IterateFollowingSiblingAxis(AnyGNode.Instance);
            }
        }

        /// <summary>Closes the iterators in use.</summary>
        public void Dispose()
        {
            _descendEnum?.Dispose();
            _siblingEnum?.Dispose();
            _ancestorEnum.Dispose();
        }
    }

    /// <summary>
    /// The preceding axis with the ancestors added, nearest first (Saxon's internal
    /// <see cref="AxisInfo.PrecedingOrAncestor"/>, for <c>xsl:number</c>).
    /// </summary>
    /// <param name="origin">The starting node.</param>
    /// <param name="predicate">The condition, or null for none.</param>
    public static ISequenceIterator IteratePrecedingOrAncestorAxis(IGNode origin, INodePredicate? predicate)
    {
        if (origin is TinyNodeImpl n && origin is not TinyAttributeImpl)
        {
            // Fast path for tinytree
            return new Tiny.PrecedingIterator(n.Tree, n, predicate, true);
        }
        var iter = new PrecedingIterator(origin, true);
        if (predicate is not null && !ReferenceEquals(predicate, AnyGNode.Instance))
        {
            return new AxisFilter(iter, predicate);
        }
        return iter;
    }

    /// <summary>
    /// The preceding axis of a node, nearest first, from its ancestors' preceding siblings and
    /// their descendants, optionally with the ancestors.
    /// </summary>
    public sealed class PrecedingIterator : ISequenceIterator
    {
        private readonly AncestorIterator _ancestorEnum;
        private ISequenceIterator? _siblingEnum;
        private DescendantIterator? _descendEnum;
        private readonly bool _includeAncestors;

        /// <summary>An iterator over the preceding axis of <paramref name="start"/>.</summary>
        /// <param name="start">The node.</param>
        /// <param name="includeAncestors">Whether to include the ancestors (the preceding-or-ancestor axis).</param>
        public PrecedingIterator(IGNode start, bool includeAncestors)
        {
            _includeAncestors = includeAncestors;
            _ancestorEnum = new AncestorIterator(start, false);
            _siblingEnum = start.NodeKind switch
            {
                SaxonType.Element or SaxonType.Text or SaxonType.Comment or SaxonType.ProcessingInstruction
                    or SaxonType.JNode => start.IteratePrecedingSiblingAxis(AnyGNode.Instance),
                _ => EmptyIterator.Instance,
            };
        }

        /// <summary>The next node, or null at the end.</summary>
        public IItem? Next()
        {
            while (true)
            {
                if (_descendEnum is not null)
                {
                    var nextd = _descendEnum.Next();
                    if (nextd is not null)
                    {
                        return nextd;
                    }
                    _descendEnum = null;
                }
                if (_siblingEnum is not null)
                {
                    var nexts = (IGNode?)_siblingEnum.Next();
                    if (nexts is not null)
                    {
                        if (nexts.HasChildNodes)
                        {
                            _descendEnum = new DescendantIterator(nexts, true, false);
                            continue;
                        }
                        _descendEnum = null;
                        return nexts;
                    }
                    _descendEnum = null;
                    _siblingEnum = null;
                }
                var nexta = (IGNode?)_ancestorEnum.Next();
                if (nexta is null)
                {
                    return null;
                }
                _siblingEnum = nexta.NodeKind == SaxonType.Document
                    ? EmptyIterator.Instance
                    : nexta.IteratePrecedingSiblingAxis(AnyGNode.Instance);
                if (_includeAncestors)
                {
                    return nexta;
                }
            }
        }

        /// <summary>Closes the iterators in use.</summary>
        public void Dispose()
        {
            _descendEnum?.Dispose();
            _siblingEnum?.Dispose();
            _ancestorEnum.Dispose();
        }
    }
}
