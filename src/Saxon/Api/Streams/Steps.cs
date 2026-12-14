// Ported from net/sf/saxon/s9api/streams/Steps.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Api.Streams;

/// <summary>
/// Steps for navigating from items: the XPath axes (with name tests and conditions), and
/// steps such as <see cref="Atomize"/>, <see cref="Text"/> and <see cref="Path(string[])"/>.
/// </summary>
/// <remarks>
/// <c>path(Step...)</c> takes steps that give nodes (the Java's <c>Step&lt;? extends XdmNode&gt;</c>).
/// </remarks>
public static class Steps
{
    private static readonly Step<XdmNode> _ancestor = new AxisStep(XdmAxis.Ancestor);
    private static readonly Step<XdmNode> _ancestorOrSelf = new AxisStep(XdmAxis.AncestorOrSelf);
    private static readonly Step<XdmNode> _attribute = new AxisStep(XdmAxis.Attribute);
    private static readonly Step<XdmNode> _child = new AxisStep(XdmAxis.Child);
    private static readonly Step<XdmNode> _descendant = new AxisStep(XdmAxis.Descendant);
    private static readonly Step<XdmNode> _descendantOrSelf = new AxisStep(XdmAxis.DescendantOrSelf);
    private static readonly Step<XdmNode> _following = new AxisStep(XdmAxis.Following);
    private static readonly Step<XdmNode> _followingSibling = new AxisStep(XdmAxis.FollowingSibling);
    private static readonly Step<XdmNode> _followingOrSelf = new AxisStep(XdmAxis.FollowingOrSelf);
    private static readonly Step<XdmNode> _followingSiblingOrSelf = new AxisStep(XdmAxis.FollowingSiblingOrSelf);
    private static readonly Step<XdmNode> _namespace = new AxisStep(XdmAxis.Namespace);
    private static readonly Step<XdmNode> _parent = new AxisStep(XdmAxis.Parent);
    private static readonly Step<XdmNode> _precedingSibling = new AxisStep(XdmAxis.PrecedingSibling);
    private static readonly Step<XdmNode> _preceding = new AxisStep(XdmAxis.Preceding);
    private static readonly Step<XdmNode> _precedingOrSelf = new AxisStep(XdmAxis.PrecedingOrSelf);
    private static readonly Step<XdmNode> _precedingSiblingOrSelf = new AxisStep(XdmAxis.PrecedingSiblingOrSelf);
    private static readonly Step<XdmNode> _self = new AxisStep(XdmAxis.Self);

    /// <summary>The root of the tree containing a node (nothing from another item).</summary>
    public static Step<XdmNode> Root() =>
        Step<XdmNode>.Of(origin => origin is XdmNode node ? [node.Root!] : []);

    /// <summary>The atomized value of the item.</summary>
    /// <exception cref="SaxonApiUncheckedException">The item can't be atomized (when the step is applied).</exception>
    public static Step<XdmAtomicValue> Atomize() => Step<XdmAtomicValue>.Of(item =>
    {
        switch (item)
        {
            case XdmAtomicValue atomic:
                return [atomic];
            case XdmNode node:
                try
                {
                    return AtomicValues(node.TypedValue);
                }
                catch (SaxonApiException e)
                {
                    throw new SaxonApiUncheckedException(e);
                }
            case XdmArray array:
                try
                {
                    return AtomicValues(XdmValue.Wrap(array.UnderlyingValue.Atomize()));
                }
                catch (Trans.XPathException e)
                {
                    throw new SaxonApiUncheckedException(new SaxonApiException(e));
                }
            default:
                throw new SaxonApiUncheckedException(new SaxonApiException("Cannot atomize supplied value"));
        }
    });

    // The items of an atomized value, each an atomic value, read lazily.
    private static IEnumerable<XdmAtomicValue> AtomicValues(XdmValue value)
    {
        foreach (var item in value)
        {
            yield return (XdmAtomicValue)item;
        }
    }

    /// <summary>The atomized value of the item, cast to an atomic type.</summary>
    /// <param name="type">The type.</param>
    /// <exception cref="ArgumentException">The type isn't atomic.</exception>
    public static Step<XdmAtomicValue> CastAs(XdmItemType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        if (!XdmAtomicType.Instance.Subsumes(type))
        {
            throw new ArgumentException("Target of castAs must be an atomic type");
        }
        var tType = type.UnderlyingItemType.PrimitiveItemType;
        var rules = type.ConversionRules;
        return Atomize().Then(Step<XdmAtomicValue>.Of(xdmItem =>
        {
            try
            {
                var source = ((XdmAtomicValue)xdmItem).UnderlyingValue;
                var converter = rules.GetConverter(source.ItemType, (IAtomicType)tType)!;
                var result = converter.Convert(source).AsAtomic();
                return [(XdmAtomicValue)XdmValue.Wrap(result)];
            }
            catch (ValidationException e)
            {
                throw new SaxonApiUncheckedException(new SaxonApiException(e));
            }
        }));
    }

    /// <summary>A step that gives nothing.</summary>
    public static Step<TU> Nothing<TU>()
        where TU : XdmItem =>
        Step<TU>.Of(_ => []);

    private static Func<XdmNode, bool> LocalNamePredicate(string given)
    {
        if (given == "*")
        {
            return Predicates.IsElement();
        }
        return item =>
        {
            var node = item.UnderlyingNode;
            return node.NodeKind == SaxonType.Element && node.LocalPart == given;
        };
    }

    private static Func<XdmNode, bool> ExpandedNamePredicate(string ns, string local)
    {
        var nsUri = NamespaceUri.Of(ns);
        return item =>
        {
            var node = item.UnderlyingNode;
            return node.NodeKind == SaxonType.Element && node.NamespaceUri.Equals(nsUri) && node.LocalPart == local;
        };
    }

    private static Func<XdmNode, bool> QNamePredicate(QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        return item =>
        {
            var node = item.UnderlyingNode;
            return node.NodeKind == SaxonType.Element
                   && ReferenceEquals(node.NamespaceUri, name.NamespaceUri)
                   && node.LocalPart == name.LocalName;
        };
    }

    /// <summary>The ancestor axis.</summary>
    public static Step<XdmNode> Ancestor() => _ancestor;

    /// <summary>The elements on the ancestor axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Ancestor(string localName) => Ancestor().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the ancestor axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Ancestor(string uri, string localName) => Ancestor().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the ancestor axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> Ancestor(QName name) => Ancestor().Where(QNamePredicate(name));

    /// <summary>The nodes on the ancestor axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Ancestor(Func<XdmNode, bool> filter) => Ancestor().Where(filter);

    /// <summary>The ancestor-or-self axis.</summary>
    public static Step<XdmNode> AncestorOrSelf() => _ancestorOrSelf;

    /// <summary>The elements on the ancestor-or-self axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> AncestorOrSelf(string localName) => AncestorOrSelf().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the ancestor-or-self axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> AncestorOrSelf(string uri, string localName) => AncestorOrSelf().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the ancestor-or-self axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> AncestorOrSelf(QName name) => AncestorOrSelf().Where(QNamePredicate(name));

    /// <summary>The nodes on the ancestor-or-self axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> AncestorOrSelf(Func<XdmNode, bool> filter) => AncestorOrSelf().Where(filter);

    /// <summary>The attribute axis.</summary>
    public static Step<XdmNode> Attribute() => _attribute;

    /// <summary>The attributes with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Attribute(string localName) =>
        localName == "*" ? Attribute() : Attribute().Where(Predicates.HasLocalName(localName));

    /// <summary>The attribute with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Attribute(string uri, string localName) => Attribute().Where(Predicates.HasName(uri, localName));

    /// <summary>The attribute with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> Attribute(QName name) => Attribute().Where(Predicates.HasName(name));

    /// <summary>The nodes on the attribute axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Attribute(Func<XdmNode, bool> filter) => Attribute().Where(filter);

    /// <summary>The child axis.</summary>
    public static Step<XdmNode> Child() => _child;

    /// <summary>The elements on the child axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Child(string localName) => Child().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the child axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Child(string uri, string localName) => Child().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the child axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> Child(QName name) => Child().Where(QNamePredicate(name));

    /// <summary>The nodes on the child axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Child(Func<XdmNode, bool> filter) => Child().Where(filter);

    /// <summary>The descendant axis.</summary>
    public static Step<XdmNode> Descendant() => _descendant;

    /// <summary>The elements on the descendant axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Descendant(string localName) => Descendant().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the descendant axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Descendant(string uri, string localName) => Descendant().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the descendant axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> Descendant(QName name) => Descendant().Where(QNamePredicate(name));

    /// <summary>The nodes on the descendant axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Descendant(Func<XdmNode, bool> filter) => Descendant().Where(filter);

    /// <summary>The descendant-or-self axis.</summary>
    public static Step<XdmNode> DescendantOrSelf() => _descendantOrSelf;

    /// <summary>The elements on the descendant-or-self axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> DescendantOrSelf(string localName) => DescendantOrSelf().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the descendant-or-self axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> DescendantOrSelf(string uri, string localName) => DescendantOrSelf().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the descendant-or-self axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> DescendantOrSelf(QName name) => DescendantOrSelf().Where(QNamePredicate(name));

    /// <summary>The nodes on the descendant-or-self axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> DescendantOrSelf(Func<XdmNode, bool> filter) => DescendantOrSelf().Where(filter);

    /// <summary>The following axis.</summary>
    public static Step<XdmNode> Following() => _following;

    /// <summary>The elements on the following axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Following(string localName) => Following().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the following axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Following(string uri, string localName) => Following().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the following axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> Following(QName name) => Following().Where(QNamePredicate(name));

    /// <summary>The nodes on the following axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Following(Func<XdmNode, bool> filter) => Following().Where(filter);

    /// <summary>The following-sibling axis.</summary>
    public static Step<XdmNode> FollowingSibling() => _followingSibling;

    /// <summary>The elements on the following-sibling axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> FollowingSibling(string localName) => FollowingSibling().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the following-sibling axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> FollowingSibling(string uri, string localName) => FollowingSibling().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the following-sibling axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> FollowingSibling(QName name) => FollowingSibling().Where(QNamePredicate(name));

    /// <summary>The nodes on the following-sibling axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> FollowingSibling(Func<XdmNode, bool> filter) => FollowingSibling().Where(filter);

    /// <summary>The following-or-self axis.</summary>
    public static Step<XdmNode> FollowingOrSelf() => _followingOrSelf;

    /// <summary>The elements on the following-or-self axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> FollowingOrSelf(string localName) => FollowingOrSelf().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the following-or-self axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> FollowingOrSelf(string uri, string localName) => FollowingOrSelf().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the following-or-self axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> FollowingOrSelf(QName name) => FollowingOrSelf().Where(QNamePredicate(name));

    /// <summary>The nodes on the following-or-self axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> FollowingOrSelf(Func<XdmNode, bool> filter) => FollowingOrSelf().Where(filter);

    /// <summary>The following-sibling-or-self axis.</summary>
    public static Step<XdmNode> FollowingSiblingOrSelf() => _followingSiblingOrSelf;

    /// <summary>The elements on the following-sibling-or-self axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> FollowingSiblingOrSelf(string localName) => FollowingSiblingOrSelf().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the following-sibling-or-self axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> FollowingSiblingOrSelf(string uri, string localName) => FollowingSiblingOrSelf().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the following-sibling-or-self axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> FollowingSiblingOrSelf(QName name) => FollowingSiblingOrSelf().Where(QNamePredicate(name));

    /// <summary>The nodes on the following-sibling-or-self axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> FollowingSiblingOrSelf(Func<XdmNode, bool> filter) => FollowingSiblingOrSelf().Where(filter);

    /// <summary>The namespace axis.</summary>
    public static Step<XdmNode> Namespace() => _namespace;

    /// <summary>The namespace node for a prefix (<c>*</c> for all).</summary>
    /// <param name="localName">The prefix.</param>
    public static Step<XdmNode> Namespace(string localName) =>
        localName == "*" ? Namespace() : Namespace().Where(Predicates.HasLocalName(localName));

    /// <summary>The nodes on the namespace axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Namespace(Func<XdmNode, bool> filter) => Namespace().Where(filter);

    /// <summary>The parent axis.</summary>
    public static Step<XdmNode> Parent() => _parent;

    /// <summary>The elements on the parent axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Parent(string localName) => Parent().Where(Predicates.IsElement()).Where(LocalNamePredicate(localName));

    /// <summary>The elements on the parent axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Parent(string uri, string localName) => Parent().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the parent axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> Parent(QName name) => Parent().Where(QNamePredicate(name));

    /// <summary>The nodes on the parent axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Parent(Func<XdmNode, bool> filter) => Parent().Where(filter);

    /// <summary>The preceding-sibling axis.</summary>
    public static Step<XdmNode> PrecedingSibling() => _precedingSibling;

    /// <summary>The elements on the preceding-sibling axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> PrecedingSibling(string localName) => PrecedingSibling().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the preceding-sibling axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> PrecedingSibling(string uri, string localName) => PrecedingSibling().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the preceding-sibling axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> PrecedingSibling(QName name) => PrecedingSibling().Where(QNamePredicate(name));

    /// <summary>The nodes on the preceding-sibling axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> PrecedingSibling(Func<XdmNode, bool> filter) => PrecedingSibling().Where(filter);

    /// <summary>The preceding axis.</summary>
    public static Step<XdmNode> Preceding() => _preceding;

    /// <summary>The elements on the preceding axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Preceding(string localName) => Preceding().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the preceding axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Preceding(string uri, string localName) => Preceding().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the preceding axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> Preceding(QName name) => Preceding().Where(QNamePredicate(name));

    /// <summary>The nodes on the preceding axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Preceding(Func<XdmNode, bool> filter) => Preceding().Where(filter);

    /// <summary>The preceding-or-self axis.</summary>
    public static Step<XdmNode> PrecedingOrSelf() => _precedingOrSelf;

    /// <summary>The elements on the preceding-or-self axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> PrecedingOrSelf(string localName) => PrecedingOrSelf().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the preceding-or-self axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> PrecedingOrSelf(string uri, string localName) => PrecedingOrSelf().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the preceding-or-self axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> PrecedingOrSelf(QName name) => PrecedingOrSelf().Where(QNamePredicate(name));

    /// <summary>The nodes on the preceding-or-self axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> PrecedingOrSelf(Func<XdmNode, bool> filter) => PrecedingOrSelf().Where(filter);

    /// <summary>The preceding-sibling-or-self axis.</summary>
    public static Step<XdmNode> PrecedingSiblingOrSelf() => _precedingSiblingOrSelf;

    /// <summary>The elements on the preceding-sibling-or-self axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> PrecedingSiblingOrSelf(string localName) => PrecedingSiblingOrSelf().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the preceding-sibling-or-self axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> PrecedingSiblingOrSelf(string uri, string localName) => PrecedingSiblingOrSelf().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the preceding-sibling-or-self axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> PrecedingSiblingOrSelf(QName name) => PrecedingSiblingOrSelf().Where(QNamePredicate(name));

    /// <summary>The nodes on the preceding-sibling-or-self axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> PrecedingSiblingOrSelf(Func<XdmNode, bool> filter) => PrecedingSiblingOrSelf().Where(filter);

    /// <summary>The self axis.</summary>
    public static Step<XdmNode> Self() => _self;

    /// <summary>The elements on the self axis with a local name, in any namespace (<c>*</c> for all).</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Self(string localName) => Self().Where(LocalNamePredicate(localName));

    /// <summary>The elements on the self axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode> Self(string uri, string localName) => Self().Where(ExpandedNamePredicate(uri, localName));

    /// <summary>The elements on the self axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode> Self(QName name) => Self().Where(QNamePredicate(name));

    /// <summary>The nodes on the self axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode> Self(Func<XdmNode, bool> filter) => Self().Where(filter);

    /// <summary>The text node children.</summary>
    public static Step<XdmNode> Text() => Child().Where(Predicates.IsText());

    /// <summary>Applies steps in turn, like a path expression; with no steps, gives nothing.</summary>
    /// <param name="steps">The steps.</param>
    public static Step<XdmNode> Path(params Step<XdmNode>[] steps) =>
        PathFromList(new List<Step<XdmNode>>(steps ?? throw new ArgumentNullException(nameof(steps))));

    private static Step<XdmNode> PathFromList(List<Step<XdmNode>> steps) => steps.Count switch
    {
        0 => Nothing<XdmNode>(),
        1 => steps[0],
        _ => steps[0].Then(PathFromList(steps.GetRange(1, steps.Count - 1))),
    };

    /// <summary>
    /// A path from simple steps: "/" (the document node at the root), ".." (the parent), "*"
    /// (child elements), "//" (descendant-or-self), "@name" (an attribute) and "name" (child
    /// elements with a local name).
    /// </summary>
    /// <param name="steps">The steps.</param>
    /// <exception cref="ArgumentException">A name isn't a valid NCName.</exception>
    public static Step<XdmNode> Path(params string[] steps)
    {
        if (steps is null)
        {
            throw new ArgumentNullException(nameof(steps));
        }
        var pathSteps = new List<Step<XdmNode>>();
        foreach (var step in steps)
        {
            if (step == "/")
            {
                pathSteps.Add(Root().Where(Predicates.IsDocument()));
            }
            else if (step == "..")
            {
                pathSteps.Add(Parent());
            }
            else if (step == "*")
            {
                pathSteps.Add(Child(Predicates.IsElement()));
            }
            else if (step == "//")
            {
                pathSteps.Add(DescendantOrSelf());
            }
            else if (step.StartsWith("@", StringComparison.Ordinal))
            {
                var name = step.Substring(1);
                if (!NameChecker.IsValidNCName(name))
                {
                    throw new ArgumentException("Invalid attribute name " + name);
                }
                pathSteps.Add(Attribute(name));
            }
            else
            {
                if (!NameChecker.IsValidNCName(step))
                {
                    throw new ArgumentException("Invalid element name " + step);
                }
                pathSteps.Add(Child(step));
            }
        }
        return PathFromList(pathSteps);
    }

    /// <summary>The whitespace-separated tokens of the item's string value, as strings.</summary>
    public static Step<XdmAtomicValue> Tokenize() => Step<XdmAtomicValue>.Of(item =>
        TokenValues(Whitespace.Tokens(item.UnderlyingValue.UnicodeStringValue)));

    private static IEnumerable<XdmAtomicValue> TokenValues(IEnumerable<StringValue> tokens)
    {
        foreach (var token in tokens)
        {
            yield return new XdmAtomicValue(token);
        }
    }

    /// <summary>The element of a document whose ID is the item's string value, if any.</summary>
    /// <param name="doc">The document.</param>
    /// <exception cref="ArgumentException">The node isn't a document node (when the step is applied).</exception>
    public static Step<XdmNode> Id(XdmNode doc)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        return Step<XdmNode>.Of(item =>
        {
            if (doc.NodeKind != XdmNodeKind.Document)
            {
                throw new ArgumentException("id() - argument is not a document node");
            }
            var target = doc.UnderlyingNode.TreeInfo.SelectId(item.StringValue, true);
            return target is null ? [] : [(XdmNode)XdmValue.Wrap(target)];
        });
    }
}
