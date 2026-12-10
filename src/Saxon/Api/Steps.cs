// Ported from net/sf/saxon/s9api/streams/Steps.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>The usual steps: the XPath axes, atomizing, tokenizing and paths.</summary>
/// <remarks>
/// The Java's <c>s9api.streams.Steps</c>, shaped as in SaxonCS's published API: each gives a
/// <see cref="Step{TInput, TResult}"/>, and filters are <see cref="Predicate{T}"/>s. (As in
/// SaxonCS, some axes' filters take any <see cref="XdmItem"/>.) The Java's own shape is
/// <see cref="Streams.Steps"/>, which these use; the XPath 4.0 <c>...-or-self</c> axes are here
/// too.
/// </remarks>
public static class Steps
{
    private static Step<XdmNode, XdmNode> From(Streams.Step<XdmNode> step) => new(step.Apply);

    private static Func<XdmNode, bool> Filter<T>(Predicate<T> filter)
        where T : XdmItem
    {
        if (filter is null)
        {
            throw new ArgumentNullException(nameof(filter));
        }
        return node => filter((T)(XdmItem)node);
    }

    /// <summary>The root of the tree a node is in.</summary>
    public static Step<XdmNode, XdmNode> Root() => From(Streams.Steps.Root());

    /// <summary>The typed values of an item (an atomic value is itself).</summary>
    public static Step<XdmItem, XdmAtomicValue> Atomize()
    {
        var step = Streams.Steps.Atomize();
        return new Step<XdmItem, XdmAtomicValue>(step.Apply);
    }

    /// <summary>The words of an atomic value's string value, split at whitespace.</summary>
    public static Step<XdmAtomicValue, XdmAtomicValue> Tokenize()
    {
        var step = Streams.Steps.Tokenize();
        return new Step<XdmAtomicValue, XdmAtomicValue>(step.Apply);
    }

    /// <summary>The text node children of a node.</summary>
    public static Step<XdmNode, XdmNode> Text() => From(Streams.Steps.Text());

    /// <summary>
    /// The elements of a document whose ID is one of the words of an item's string value, as
    /// <c>fn:id</c> gives them.
    /// </summary>
    /// <param name="doc">The document.</param>
    /// <exception cref="ArgumentException">The node isn't a document node.</exception>
#pragma warning disable CA1720, IDE1006 // Named as in SaxonCS
    public static Step<XdmNode, XdmNode> id(XdmNode doc) => From(Streams.Steps.Id(doc));
#pragma warning restore CA1720, IDE1006

    /// <summary>
    /// A path of steps, each a child element name (in any namespace), <c>*</c>, <c>@name</c>,
    /// <c>@*</c>, <c>..</c>, <c>.</c>, <c>/</c> or <c>//</c>, as <see cref="Streams.Steps.Path(string[])"/> reads them.
    /// </summary>
    /// <param name="steps">The steps.</param>
    public static Step<XdmNode, XdmNode> Path(params string[] steps) => From(Streams.Steps.Path(steps));

    /// <summary>A path of steps, each applied to the nodes the one before gives.</summary>
    /// <param name="steps">The steps.</param>
    public static Step<XdmNode, XdmNode> PathFromList(List<Step<XdmNode, XdmNode>> steps)
    {
        if (steps is null)
        {
            throw new ArgumentNullException(nameof(steps));
        }
        var result = Self();
        foreach (var step in steps)
        {
            result = result.Then(step);
        }
        return result;
    }

    /// <summary>The namespace nodes of an element.</summary>
    public static Step<XdmNode, XdmNode> Namespace() => From(Streams.Steps.Namespace());

    /// <summary>The namespace node of an element that binds a prefix.</summary>
    /// <param name="localName">The prefix.</param>
    public static Step<XdmNode, XdmNode> Namespace(string localName) => From(Streams.Steps.Namespace(localName));

    /// <summary>The namespace nodes of an element that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Namespace(Predicate<XdmItem> filter) => From(Streams.Steps.Namespace(Filter(filter)));

    /// <summary>The <c>ancestor</c> axis.</summary>
    public static Step<XdmNode, XdmNode> Ancestor() => From(Streams.Steps.Ancestor());

    /// <summary>The nodes on the <c>ancestor</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Ancestor(string localName) => From(Streams.Steps.Ancestor(localName));

    /// <summary>The nodes on the <c>ancestor</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Ancestor(string uri, string localName) => From(Streams.Steps.Ancestor(uri, localName));

    /// <summary>The nodes on the <c>ancestor</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> Ancestor(QName name) => From(Streams.Steps.Ancestor(name));

    /// <summary>The nodes on the <c>ancestor</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Ancestor(Predicate<XdmItem> filter) => From(Streams.Steps.Ancestor(Filter(filter)));

    /// <summary>The <c>ancestor-or-self</c> axis.</summary>
    public static Step<XdmNode, XdmNode> AncestorOrSelf() => From(Streams.Steps.AncestorOrSelf());

    /// <summary>The nodes on the <c>ancestor-or-self</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> AncestorOrSelf(string localName) => From(Streams.Steps.AncestorOrSelf(localName));

    /// <summary>The nodes on the <c>ancestor-or-self</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> AncestorOrSelf(string uri, string localName) => From(Streams.Steps.AncestorOrSelf(uri, localName));

    /// <summary>The nodes on the <c>ancestor-or-self</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> AncestorOrSelf(QName name) => From(Streams.Steps.AncestorOrSelf(name));

    /// <summary>The nodes on the <c>ancestor-or-self</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> AncestorOrSelf(Predicate<XdmItem> filter) => From(Streams.Steps.AncestorOrSelf(Filter(filter)));

    /// <summary>The <c>attribute</c> axis.</summary>
    public static Step<XdmNode, XdmNode> Attribute() => From(Streams.Steps.Attribute());

    /// <summary>The nodes on the <c>attribute</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Attribute(string localName) => From(Streams.Steps.Attribute(localName));

    /// <summary>The nodes on the <c>attribute</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Attribute(string uri, string localName) => From(Streams.Steps.Attribute(uri, localName));

    /// <summary>The nodes on the <c>attribute</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> Attribute(QName name) => From(Streams.Steps.Attribute(name));

    /// <summary>The nodes on the <c>attribute</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Attribute(Predicate<XdmNode> filter) => From(Streams.Steps.Attribute(Filter(filter)));

    /// <summary>The <c>child</c> axis.</summary>
    public static Step<XdmNode, XdmNode> Child() => From(Streams.Steps.Child());

    /// <summary>The nodes on the <c>child</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Child(string localName) => From(Streams.Steps.Child(localName));

    /// <summary>The nodes on the <c>child</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Child(string uri, string localName) => From(Streams.Steps.Child(uri, localName));

    /// <summary>The nodes on the <c>child</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> Child(QName name) => From(Streams.Steps.Child(name));

    /// <summary>The nodes on the <c>child</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Child(Predicate<XdmNode> filter) => From(Streams.Steps.Child(Filter(filter)));

    /// <summary>The <c>descendant</c> axis.</summary>
    public static Step<XdmNode, XdmNode> Descendant() => From(Streams.Steps.Descendant());

    /// <summary>The nodes on the <c>descendant</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Descendant(string localName) => From(Streams.Steps.Descendant(localName));

    /// <summary>The nodes on the <c>descendant</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Descendant(string uri, string localName) => From(Streams.Steps.Descendant(uri, localName));

    /// <summary>The nodes on the <c>descendant</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> Descendant(QName name) => From(Streams.Steps.Descendant(name));

    /// <summary>The nodes on the <c>descendant</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Descendant(Predicate<XdmNode> filter) => From(Streams.Steps.Descendant(Filter(filter)));

    /// <summary>The <c>descendant-or-self</c> axis.</summary>
    public static Step<XdmNode, XdmNode> DescendantOrSelf() => From(Streams.Steps.DescendantOrSelf());

    /// <summary>The nodes on the <c>descendant-or-self</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> DescendantOrSelf(string localName) => From(Streams.Steps.DescendantOrSelf(localName));

    /// <summary>The nodes on the <c>descendant-or-self</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> DescendantOrSelf(string uri, string localName) => From(Streams.Steps.DescendantOrSelf(uri, localName));

    /// <summary>The nodes on the <c>descendant-or-self</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> DescendantOrSelf(QName name) => From(Streams.Steps.DescendantOrSelf(name));

    /// <summary>The nodes on the <c>descendant-or-self</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> DescendantOrSelf(Predicate<XdmNode> filter) => From(Streams.Steps.DescendantOrSelf(Filter(filter)));

    /// <summary>The <c>following</c> axis.</summary>
    public static Step<XdmNode, XdmNode> Following() => From(Streams.Steps.Following());

    /// <summary>The nodes on the <c>following</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Following(string localName) => From(Streams.Steps.Following(localName));

    /// <summary>The nodes on the <c>following</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Following(string uri, string localName) => From(Streams.Steps.Following(uri, localName));

    /// <summary>The nodes on the <c>following</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> Following(QName name) => From(Streams.Steps.Following(name));

    /// <summary>The nodes on the <c>following</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Following(Predicate<XdmItem> filter) => From(Streams.Steps.Following(Filter(filter)));

    /// <summary>The <c>following-sibling</c> axis.</summary>
    public static Step<XdmNode, XdmNode> FollowingSibling() => From(Streams.Steps.FollowingSibling());

    /// <summary>The nodes on the <c>following-sibling</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> FollowingSibling(string localName) => From(Streams.Steps.FollowingSibling(localName));

    /// <summary>The nodes on the <c>following-sibling</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> FollowingSibling(string uri, string localName) => From(Streams.Steps.FollowingSibling(uri, localName));

    /// <summary>The nodes on the <c>following-sibling</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> FollowingSibling(QName name) => From(Streams.Steps.FollowingSibling(name));

    /// <summary>The nodes on the <c>following-sibling</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> FollowingSibling(Predicate<XdmItem> filter) => From(Streams.Steps.FollowingSibling(Filter(filter)));

    /// <summary>The <c>parent</c> axis.</summary>
    public static Step<XdmNode, XdmNode> Parent() => From(Streams.Steps.Parent());

    /// <summary>The nodes on the <c>parent</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Parent(string localName) => From(Streams.Steps.Parent(localName));

    /// <summary>The nodes on the <c>parent</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Parent(string uri, string localName) => From(Streams.Steps.Parent(uri, localName));

    /// <summary>The nodes on the <c>parent</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> Parent(QName name) => From(Streams.Steps.Parent(name));

    /// <summary>The nodes on the <c>parent</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Parent(Predicate<XdmItem> filter) => From(Streams.Steps.Parent(Filter(filter)));

    /// <summary>The <c>preceding</c> axis.</summary>
    public static Step<XdmNode, XdmNode> Preceding() => From(Streams.Steps.Preceding());

    /// <summary>The nodes on the <c>preceding</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Preceding(string localName) => From(Streams.Steps.Preceding(localName));

    /// <summary>The nodes on the <c>preceding</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Preceding(string uri, string localName) => From(Streams.Steps.Preceding(uri, localName));

    /// <summary>The nodes on the <c>preceding</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> Preceding(QName name) => From(Streams.Steps.Preceding(name));

    /// <summary>The nodes on the <c>preceding</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Preceding(Predicate<XdmItem> filter) => From(Streams.Steps.Preceding(Filter(filter)));

    /// <summary>The <c>preceding-sibling</c> axis.</summary>
    public static Step<XdmNode, XdmNode> PrecedingSibling() => From(Streams.Steps.PrecedingSibling());

    /// <summary>The nodes on the <c>preceding-sibling</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> PrecedingSibling(string localName) => From(Streams.Steps.PrecedingSibling(localName));

    /// <summary>The nodes on the <c>preceding-sibling</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> PrecedingSibling(string uri, string localName) => From(Streams.Steps.PrecedingSibling(uri, localName));

    /// <summary>The nodes on the <c>preceding-sibling</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> PrecedingSibling(QName name) => From(Streams.Steps.PrecedingSibling(name));

    /// <summary>The nodes on the <c>preceding-sibling</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> PrecedingSibling(Predicate<XdmItem> filter) => From(Streams.Steps.PrecedingSibling(Filter(filter)));

    /// <summary>The <c>self</c> axis.</summary>
    public static Step<XdmNode, XdmNode> Self() => From(Streams.Steps.Self());

    /// <summary>The nodes on the <c>self</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Self(string localName) => From(Streams.Steps.Self(localName));

    /// <summary>The nodes on the <c>self</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> Self(string uri, string localName) => From(Streams.Steps.Self(uri, localName));

    /// <summary>The nodes on the <c>self</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> Self(QName name) => From(Streams.Steps.Self(name));

    /// <summary>The nodes on the <c>self</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> Self(Predicate<XdmNode> filter) => From(Streams.Steps.Self(Filter(filter)));

    /// <summary>The <c>following-or-self</c> axis.</summary>
    public static Step<XdmNode, XdmNode> FollowingOrSelf() => From(Streams.Steps.FollowingOrSelf());

    /// <summary>The nodes on the <c>following-or-self</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> FollowingOrSelf(string localName) => From(Streams.Steps.FollowingOrSelf(localName));

    /// <summary>The nodes on the <c>following-or-self</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> FollowingOrSelf(string uri, string localName) => From(Streams.Steps.FollowingOrSelf(uri, localName));

    /// <summary>The nodes on the <c>following-or-self</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> FollowingOrSelf(QName name) => From(Streams.Steps.FollowingOrSelf(name));

    /// <summary>The nodes on the <c>following-or-self</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> FollowingOrSelf(Predicate<XdmNode> filter) => From(Streams.Steps.FollowingOrSelf(Filter(filter)));

    /// <summary>The <c>following-sibling-or-self</c> axis.</summary>
    public static Step<XdmNode, XdmNode> FollowingSiblingOrSelf() => From(Streams.Steps.FollowingSiblingOrSelf());

    /// <summary>The nodes on the <c>following-sibling-or-self</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> FollowingSiblingOrSelf(string localName) => From(Streams.Steps.FollowingSiblingOrSelf(localName));

    /// <summary>The nodes on the <c>following-sibling-or-self</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> FollowingSiblingOrSelf(string uri, string localName) => From(Streams.Steps.FollowingSiblingOrSelf(uri, localName));

    /// <summary>The nodes on the <c>following-sibling-or-self</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> FollowingSiblingOrSelf(QName name) => From(Streams.Steps.FollowingSiblingOrSelf(name));

    /// <summary>The nodes on the <c>following-sibling-or-self</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> FollowingSiblingOrSelf(Predicate<XdmNode> filter) => From(Streams.Steps.FollowingSiblingOrSelf(Filter(filter)));

    /// <summary>The <c>preceding-or-self</c> axis.</summary>
    public static Step<XdmNode, XdmNode> PrecedingOrSelf() => From(Streams.Steps.PrecedingOrSelf());

    /// <summary>The nodes on the <c>preceding-or-self</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> PrecedingOrSelf(string localName) => From(Streams.Steps.PrecedingOrSelf(localName));

    /// <summary>The nodes on the <c>preceding-or-self</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> PrecedingOrSelf(string uri, string localName) => From(Streams.Steps.PrecedingOrSelf(uri, localName));

    /// <summary>The nodes on the <c>preceding-or-self</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> PrecedingOrSelf(QName name) => From(Streams.Steps.PrecedingOrSelf(name));

    /// <summary>The nodes on the <c>preceding-or-self</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> PrecedingOrSelf(Predicate<XdmNode> filter) => From(Streams.Steps.PrecedingOrSelf(Filter(filter)));

    /// <summary>The <c>preceding-sibling-or-self</c> axis.</summary>
    public static Step<XdmNode, XdmNode> PrecedingSiblingOrSelf() => From(Streams.Steps.PrecedingSiblingOrSelf());

    /// <summary>The nodes on the <c>preceding-sibling-or-self</c> axis with a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> PrecedingSiblingOrSelf(string localName) => From(Streams.Steps.PrecedingSiblingOrSelf(localName));

    /// <summary>The nodes on the <c>preceding-sibling-or-self</c> axis with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Step<XdmNode, XdmNode> PrecedingSiblingOrSelf(string uri, string localName) => From(Streams.Steps.PrecedingSiblingOrSelf(uri, localName));

    /// <summary>The nodes on the <c>preceding-sibling-or-self</c> axis with a name.</summary>
    /// <param name="name">The name.</param>
    public static Step<XdmNode, XdmNode> PrecedingSiblingOrSelf(QName name) => From(Streams.Steps.PrecedingSiblingOrSelf(name));

    /// <summary>The nodes on the <c>preceding-sibling-or-self</c> axis that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public static Step<XdmNode, XdmNode> PrecedingSiblingOrSelf(Predicate<XdmNode> filter) => From(Streams.Steps.PrecedingSiblingOrSelf(Filter(filter)));
}
