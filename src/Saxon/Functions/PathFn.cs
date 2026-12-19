// Ported from net/sf/saxon/functions/PathFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// <c>fn:path</c>: the path from the root of a node's tree to the node, as an XPath
/// expression. (Java <c>PathFn</c>.)
/// </summary>
/// <remarks>
/// Not ported: XPath 4.0's options (<c>getOptionDetails</c>, which needs <c>LocalUnionType</c>)
/// and paths to JNodes (<c>makeJPath</c>), which Saxon-HE never reaches because it has no
/// XPath 4.0; nor the XPath 4.0 context value (<c>Parcel</c>). <c>fn:path#0</c> is a
/// <see cref="ContextItemAccessorFunction"/>, as in the Java.
/// </remarks>
internal class PathFn : SystemFunction, IContextAccessorFunction
{
    private IItem? _boundContextItem;

    /// <inheritdoc/>
    public bool DependsOnContext => Arity == 0;

    /// <inheritdoc/>
    public IFunctionItem BindContext(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        _boundContextItem = context.ContextItem;
        return this;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        INodeInfo node;
        if (arguments.Length == 0)
        {
            var item = (_boundContextItem ?? context?.ContextItem)
                ?? throw new XPathException("In call to fn:path(), the context item is absent", "XPDY0002");
            node = item as INodeInfo
                ?? throw new XPathException("In call to fn:path(), the context item is not a node", "XPTY0004");
        }
        else
        {
            if (arguments[0].Head() is not INodeInfo n)
            {
                return EmptySequence.Instance;
            }
            node = n;
        }
        return MakePath(node, true, false, new Dictionary<NamespaceUri, string>(), null, context);
    }

    /// <summary>Makes the path to a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="withIndex">Whether to give the position of each step (XPath 4.0's <c>indexes</c> option).</param>
    /// <param name="lexical">Whether to use lexical QNames (XPath 4.0's <c>lexical</c> option).</param>
    /// <param name="namespaces">Prefixes to use for namespaces, by URI (XPath 4.0's <c>namespaces</c> option).</param>
    /// <param name="origin">The node the path starts from, or null for the root (XPath 4.0's <c>origin</c> option).</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The path.</returns>
    /// <exception cref="XPathException">FOPA0001: the origin isn't an ancestor of the node.</exception>
    public static StringValue MakePath(INodeInfo node, bool withIndex, bool lexical,
                                       IDictionary<NamespaceUri, string> namespaces, INodeInfo? origin,
                                       IXPathContext? context)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (namespaces is null)
        {
            throw new ArgumentNullException(nameof(namespaces));
        }
        if (node.NodeKind == SaxonType.Document && origin is null)
        {
            return StringValue.MakeStringValue("/");
        }
        var fsb = new StringBuilder(256);
        var iter = node.IterateAncestorOrSelfAxis(AnyGNodeType.Instance);
        var first = true;
        while (iter.Next() is INodeInfo n)
        {
            if (origin is not null && n.Equals(origin) && !first)
            {
                var path = fsb.ToString();
                if (path.StartsWith("/", StringComparison.Ordinal))
                {
                    path = path.Substring(1);
                }
                return new StringValue(path);
            }
            first = false;
            if (n.Parent is null)
            {
                if (origin is not null)
                {
                    throw new XPathException(
                        "In fn:path, the origin node must be an ancestor of the target node", "FOPA0001");
                }
                if (n.NodeKind == SaxonType.Document)
                {
                    return new StringValue(fsb.ToString());
                }
                if (lexical)
                {
                    fsb.Insert(0, "fn:root()");
                    return new StringValue(fsb.ToString());
                }
                fsb.Insert(0, Qualifier(NamespaceUri.Fn, namespaces) + "root()");
                return new StringValue(fsb.ToString());
            }
            var fsb2 = new StringBuilder(256);
            switch (n.NodeKind)
            {
                case SaxonType.Document:
                    return new StringValue(fsb.ToString());
                case SaxonType.Element:
                    if (lexical)
                    {
                        fsb2.Append('/').Append(n.DisplayName);
                    }
                    else
                    {
                        fsb2.Append('/').Append(Qualifier(n.NamespaceUri, namespaces)).Append(n.LocalPart);
                    }
                    AppendIndex(fsb2, n, withIndex, context);
                    break;
                case SaxonType.Attribute:
                    fsb2.Append("/@");
                    if (lexical)
                    {
                        fsb2.Append(n.DisplayName);
                    }
                    else
                    {
                        if (!n.NamespaceUri.Equals(NamespaceUri.Null))
                        {
                            fsb2.Append(Qualifier(n.NamespaceUri, namespaces));
                        }
                        fsb2.Append(n.LocalPart);
                    }
                    break;
                case SaxonType.Text:
                    fsb2.Append("/text()");
                    AppendIndex(fsb2, n, withIndex, context);
                    break;
                case SaxonType.Comment:
                    fsb2.Append("/comment()");
                    AppendIndex(fsb2, n, withIndex, context);
                    break;
                case SaxonType.ProcessingInstruction:
                    fsb2.Append("/processing-instruction(").Append(n.LocalPart).Append(')');
                    AppendIndex(fsb2, n, withIndex, context);
                    break;
                case SaxonType.Namespace:
                    fsb2.Append("/namespace::");
                    if (n.LocalPart.Length == 0)
                    {
                        fsb2.Append("*[").Append(Qualifier(NamespaceUri.Fn, namespaces)).Append("local-name()=\"\"]");
                    }
                    else
                    {
                        fsb2.Append(n.LocalPart);
                    }
                    break;
                default:
                    throw new InvalidOperationException("Unknown node kind " + n.NodeKind);
            }
            fsb2.Append(fsb);
            fsb = fsb2;
        }
        fsb.Insert(0, "Q{http://www.w3.org/2005/xpath-functions}root()");
        return new StringValue(fsb.ToString());
    }

    private static void AppendIndex(StringBuilder sb, INodeInfo n, bool withIndex, IXPathContext? context)
    {
        if (withIndex)
        {
            sb.Append('[').Append(Navigator.GetNumberSimple(n, context).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(']');
        }
    }

    private static string Qualifier(NamespaceUri uri, IDictionary<NamespaceUri, string> namespaces)
    {
        if (namespaces.TryGetValue(uri, out var prefix))
        {
            return prefix.Length == 0 ? prefix : prefix + ":";
        }
        return "Q{" + uri + "}";
    }
}
