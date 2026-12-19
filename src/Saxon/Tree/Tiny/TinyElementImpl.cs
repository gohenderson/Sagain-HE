// Ported from net/sf/saxon/tree/tiny/TinyElementImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Tree.Tiny;

/// <summary>An element node of a tiny tree. (Java <c>TinyElementImpl</c>.)</summary>
/// <remarks>
/// The Java's <c>hasUniformNamespaces</c> (always false) and its unused
/// <c>isSkipValidator</c> aren't ported.
/// </remarks>
internal class TinyElementImpl : TinyParentNodeImpl
{
    /// <summary>An element of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    public TinyElementImpl(TinyTree tree, int nodeNr)
        : base(tree, nodeNr)
    {
    }

    /// <summary><see cref="SaxonType.Element"/>.</summary>
    public sealed override int NodeKind => SaxonType.Element;

    /// <summary>
    /// The base URI: the tree's, if every node has the same one; otherwise worked out from
    /// <c>xml:base</c> and entities (<see cref="Navigator.GetBaseUri(INodeInfo, Predicate{INodeInfo})"/>)
    /// and remembered.
    /// </summary>
    public override string? BaseUri
    {
        get
        {
            if (tree.UniformBaseUri is { } uniform)
            {
                return uniform;
            }
            lock (tree.SyncRoot)
            {
                tree.knownBaseUris ??= [];
                if (!tree.knownBaseUris.TryGetValue(nodeNr, out var uri) || uri is null)
                {
                    uri = Navigator.GetBaseUri(this, n => tree.IsTopWithinEntity(((TinyElementImpl)n).NodeNumber));
                    tree.knownBaseUris[nodeNr] = uri;
                }
                return uri;
            }
        }
    }

    /// <summary>The element's type annotation.</summary>
    public override ISchemaType? SchemaType => tree.GetSchemaType(nodeNr);

    /// <summary>The element's typed value.</summary>
    /// <exception cref="Trans.XPathException">The element has no typed value.</exception>
    public override IAtomicSequence Atomize() => tree.GetTypedValueOfElement(this);

    /// <summary>
    /// The namespaces declared or undeclared on this element: the differences between its
    /// in-scope namespaces and its parent's.
    /// </summary>
    /// <param name="buffer">Not used.</param>
    public override NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer)
    {
        var parent = Parent;
        if (parent is not null && parent.NodeKind == SaxonType.Element)
        {
            return AllNamespaces!.GetDifferences(parent.AllNamespaces!, false);
        }
        return AllNamespaces!.GetNamespaceBindings();
    }

    /// <summary>The element's in-scope namespaces.</summary>
    public override NamespaceMap? AllNamespaces => tree.namespaceMaps[tree.beta[nodeNr]];

    /// <summary>The value of one of the element's attributes, or null if it hasn't got it.</summary>
    /// <param name="uri">The attribute's namespace.</param>
    /// <param name="local">The attribute's local name.</param>
    public override string? GetAttributeValue(NamespaceUri uri, string local)
    {
        var a = tree.alpha[nodeNr];
        if (a < 0)
        {
            return null;
        }
        var pool = NamePool;
        while (a < tree.numberOfAttributes && tree.attParent[a] == nodeNr)
        {
            var nc = tree.attCode[a];
            var name = pool.GetUnprefixedQName(nc)!;
            if (name.LocalPart == local && name.HasUri(uri))
            {
                return tree.attValue[a];
            }
            a++;
        }
        return null;
    }

    /// <summary>The value of the element's attribute with a fingerprint, or null if it hasn't got it.</summary>
    /// <param name="fp">The attribute name's fingerprint.</param>
    public virtual string? GetAttributeValue(int fp)
    {
        var a = tree.alpha[nodeNr];
        if (a < 0)
        {
            return null;
        }
        while (a < tree.numberOfAttributes && tree.attParent[a] == nodeNr)
        {
            if (fp == (tree.attCode[a] & NamePool.FpMask))
            {
                return tree.attValue[a];
            }
            a++;
        }
        return null;
    }

    /// <summary>The element's attribute node with a fingerprint, or null if it hasn't got it.</summary>
    /// <param name="fp">The attribute name's fingerprint.</param>
    public TinyAttributeImpl? GetAttributeNode(int fp)
    {
        var index = tree.alpha[nodeNr];
        if (index < 0)
        {
            return null;
        }
        while (index < tree.numberOfAttributes && tree.attParent[index] == nodeNr)
        {
            if (fp == (tree.attCode[index] & NamePool.FpMask))
            {
                return tree.GetAttributeNode(index);
            }
            index++;
        }
        return null;
    }

    /// <summary>The element's attributes that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public override ISequenceIterator IterateAttributeAxis(INodePredicate? predicate)
    {
        if (tree.alpha[nodeNr] < 0)
        {
            return EmptyIterator.Instance;
        }
        if (predicate is INamedXNodePredicate fpTest)
        {
            var fp = fpTest.RequiredFingerprint;
            if (fp != -1 && fpTest.NodeKind == SaxonType.Attribute)
            {
                var index = tree.alpha[nodeNr];
                while (index < tree.numberOfAttributes && tree.attParent[index] == nodeNr)
                {
                    if (fp == (tree.attCode[index] & NamePool.FpMask))
                    {
                        var att = tree.GetAttributeNode(index);
                        if (fpTest.IsFingerprintSufficient || predicate.Test(att))
                        {
                            return new SingletonIterator(att);
                        }
                        return EmptyIterator.Instance;
                    }
                    index++;
                }
                return EmptyIterator.Instance;
            }
        }
        if (ReferenceEquals(predicate, NodeKindType.Attribute))
        {
            predicate = NodePredicateLambda.Of(_ => true);
        }
        return new AttributeIterator(tree, nodeNr, predicate);
    }

    /// <summary>Copies the element and its subtree to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy, as <see cref="CopyOptions"/> flags.</param>
    /// <param name="location">The location to give the copied nodes.</param>
    /// <exception cref="Trans.XPathException">
    /// Type annotations are copied without namespaces, and some content is a QName or
    /// NOTATION (XTTE0950 in XSLT, XQTY0086 otherwise).
    /// </exception>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        var copyTypes = CopyOptions.Includes(copyOptions, CopyOptions.TypeAnnotations);
        var copyForUpdate = CopyOptions.Includes(copyOptions, CopyOptions.ForUpdate);

        short level = -1;
        var closePending = false;
        var startLevel = tree.depth[nodeNr];
        var disallowNamespaceSensitiveContent =
            ((copyOptions & CopyOptions.TypeAnnotations) != 0) && ((copyOptions & CopyOptions.AllNamespaces) == 0);
        var config = tree.Configuration;
        var pool = config.NamePool;
        var next = nodeNr;

        var pipe = receiver.PipelineConfiguration;
        var informee = pipe.CopyInformee;

        ISchemaType elementType = Untyped.Instance;
        ISimpleType attributeType = BuiltInAtomicType.UntypedAtomic;
        IAttributeMap emptyAttributes = EmptyAttributeMap.Instance;

        do
        {
            var nodeLevel = tree.depth[next];

            // We've found the next node to copy; finish off any elements that need to be closed

            if (closePending)
            {
                level++;
            }

            for (; level > nodeLevel; level--)
            {
                receiver.EndElement();
            }

            // Now deal with the current node

            level = nodeLevel;

            int kind = tree.nodeKind[next];
            switch (kind)
            {
                case SaxonType.Element:
                case SaxonType.TextualElement:
                    {
                        var isTextualElement = kind == SaxonType.TextualElement;
                        var receiverOptions = ReceiverOption.BequeathInheritedNamespacesOnly;
                        if (copyForUpdate)
                        {
                            receiverOptions |= ReceiverOption.MutableTree;
                        }
                        if (copyTypes)
                        {
                            elementType = tree.GetSchemaType(next);
                            if (disallowNamespaceSensitiveContent)
                            {
                                try
                                {
                                    CheckNotNamespaceSensitiveElement(elementType, next);
                                }
                                catch (CopyNamespaceSensitiveException e)
                                {
                                    throw e.WithErrorCode(pipe.IsXslt ? "XTTE0950" : "XQTY0086");
                                }
                            }
                        }

                        if (informee is not null)
                        {
                            if (informee(tree.GetNode(next)) is ILocation loc)
                            {
                                location = loc;
                            }
                        }

                        var nameCode = tree.nameCode[next];
                        var fp = nameCode & NamePool.FpMask;
                        var prefix = tree.GetPrefix(next)!;

                        if (location.LineNumber < tree.GetLineNumber(next))
                        {
                            var systemId = location.SystemId ?? SystemId;
                            location = new Loc(systemId, tree.GetLineNumber(next), tree.GetColumnNumber(next));
                        }

                        var namespaces = NamespaceMap.Empty;
                        var addAttributeNamespaces = false;
                        if (tree.usesNamespaces)
                        {
                            if ((copyOptions & CopyOptions.AllNamespaces) != 0)
                            {
                                if (isTextualElement)
                                {
                                    var parent = GetParentNodeNr(tree, next);
                                    namespaces = tree.namespaceMaps[tree.beta[parent]];
                                }
                                else
                                {
                                    namespaces = tree.namespaceMaps[tree.beta[next]];
                                }
                            }
                            else
                            {
                                addAttributeNamespaces = true;
                                var uri = pool.GetUri(nameCode);
                                if (!uri.IsEmpty)
                                {
                                    namespaces = NamespaceMap.Of(prefix, uri);
                                }
                            }
                        }

                        if (isTextualElement)
                        {
                            closePending = false;
                            receiver.StartElement(new CodedName(fp, prefix, pool), elementType, emptyAttributes,
                                namespaces, location, receiverOptions);
                            var value = TinyTextImpl.GetStringValue(tree, next);
                            receiver.Characters(value, location, ReceiverOption.WholeTextNode);
                            receiver.EndElement();
                        }
                        else
                        {
                            closePending = true;

                            IAttributeMap attributes;
                            var att = tree.alpha[next];
                            if (att >= 0)
                            {
                                attributes = EmptyAttributeMap.Instance;
                                var attParent = tree.attParent;
                                while (att < tree.numberOfAttributes && attParent[att] == next)
                                {
                                    var attCode = tree.attCode[att];
                                    var attfp = attCode & NamePool.FpMask;
                                    if (copyTypes)
                                    {
                                        attributeType = tree.GetAttributeType(att);
                                        if (disallowNamespaceSensitiveContent)
                                        {
                                            try
                                            {
                                                CheckNotNamespaceSensitiveAttribute(attributeType, att);
                                            }
                                            catch (CopyNamespaceSensitiveException e)
                                            {
                                                throw e.WithErrorCode(pipe.IsXslt ? "XTTE0950" : "XQTY0086");
                                            }
                                        }
                                    }
                                    var attPrefix = tree.prefixPool.GetPrefix(attCode >> 20);
                                    var attProps = ReceiverOption.NotADuplicate;
                                    if (tree.IsIdAttribute(att))
                                    {
                                        attProps |= ReceiverOption.IsId;
                                    }
                                    if (tree.IsIdrefAttribute(att))
                                    {
                                        attProps |= ReceiverOption.IsIdref;
                                    }
                                    attributes = attributes.Put(new AttributeInfo(new CodedName(attfp, attPrefix, pool),
                                        attributeType, tree.attValue[att], location, attProps));
                                    if (addAttributeNamespaces && attPrefix.Length != 0)
                                    {
                                        namespaces = namespaces.Put(attPrefix, pool.GetUri(attCode));
                                    }
                                    att++;
                                }
                            }
                            else
                            {
                                attributes = emptyAttributes;
                            }

                            receiver.StartElement(new CodedName(fp, prefix, pool), elementType, attributes, namespaces,
                                location, receiverOptions);
                        }
                        break;
                    }

                case SaxonType.Text:
                    {
                        closePending = false;
                        var value = TinyTextImpl.GetStringValue(tree, next);
                        receiver.Characters(value, location, ReceiverOption.WholeTextNode);
                        break;
                    }

                case SaxonType.WhitespaceText:
                    {
                        closePending = false;
                        UnicodeString value = new CompressedWhitespace(WhitespaceTextImpl.GetLongValue(tree, next));
                        receiver.Characters(value, location, ReceiverOption.WholeTextNode);
                        break;
                    }

                case SaxonType.Comment:
                    {
                        closePending = false;
                        var start = tree.alpha[next];
                        var len = tree.beta[next];
                        if (len > 0)
                        {
                            receiver.Comment(tree.commentBuffer!.Substring(start, start + len), location, ReceiverOption.None);
                        }
                        else
                        {
                            receiver.Comment(EmptyUnicodeString.Instance, Loc.None, ReceiverOption.None);
                        }
                        break;
                    }

                case SaxonType.ProcessingInstruction:
                    {
                        closePending = false;
                        var pi = tree.GetNode(next);
                        receiver.ProcessingInstruction(pi.LocalPart, pi.UnicodeStringValue, location, ReceiverOption.None);
                        break;
                    }

                case SaxonType.ParentPointer:
                    closePending = false;
                    break;

                default:
                    break;
            }

            next++;
        }
        while (next < tree.numberOfNodes && tree.depth[next] > startLevel);

        // close all remaining elements

        if (closePending)
        {
            level++;
        }
        for (; level > startLevel; level--)
        {
            receiver.EndElement();
        }
    }

    /// <summary>
    /// Throws if an element's type is namespace-sensitive (a QName or NOTATION, or a list or
    /// union whose value contains one), for a copy that keeps types but not namespaces.
    /// </summary>
    /// <param name="type">The element's type.</param>
    /// <param name="nodeNr">The element's node number.</param>
    /// <exception cref="CopyNamespaceSensitiveException">It is.</exception>
    protected void CheckNotNamespaceSensitiveElement(ISchemaType type, int nodeNr)
    {
        if (type is ISimpleType simple && simple.IsNamespaceSensitive)
        {
            if (type.IsAtomicType)
            {
                throw new CopyNamespaceSensitiveException("Cannot copy QName or NOTATION values without copying namespaces");
            }
            // For a union or list type, we need to check whether the actual value is namespace-sensitive
            var value = tree.GetTypedValueOfElement(nodeNr);
            foreach (var val in value)
            {
                if (val.PrimitiveType.IsNamespaceSensitive)
                {
                    throw new CopyNamespaceSensitiveException("Cannot copy QName or NOTATION values without copying namespaces");
                }
            }
        }
    }

    private void CheckNotNamespaceSensitiveAttribute(ISimpleType type, int nodeNr)
    {
        if (type.IsNamespaceSensitive)
        {
            if (type.IsAtomicType)
            {
                throw new CopyNamespaceSensitiveException("Cannot copy QName or NOTATION values without copying namespaces");
            }
            // For a union or list type, we need to check whether the actual value is namespace-sensitive
            var value = tree.GetTypedValueOfAttribute(null, nodeNr);
            foreach (var val in value)
            {
                if (val.PrimitiveType.IsNamespaceSensitive)
                {
                    throw new CopyNamespaceSensitiveException("Cannot copy QName or NOTATION values without copying namespaces");
                }
            }
        }
    }

    /// <summary>Whether the element has the is-id property.</summary>
    public override bool IsId => tree.IsIdElement(nodeNr);

    /// <summary>Whether the element has the is-idref property.</summary>
    public override bool IsIdref => tree.IsIdrefElement(nodeNr);
}
