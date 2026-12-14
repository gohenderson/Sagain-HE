// Ported from net/sf/saxon/s9api/streams/Predicates.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Api.Streams;

/// <summary>Conditions on items, for <see cref="Step{T}.Where"/> and <see cref="XdmStream{T}.Where"/>.</summary>
/// <remarks>
/// The Java's <c>Predicate</c> is a <see cref="Func{T, TResult}"/> returning a bool; a condition
/// on any item can be used where one on nodes is wanted. <c>not</c> is <see cref="Not{T}"/>.
/// <see cref="MatchesRegex"/> uses .NET's regular expressions where the Java uses Java's.
/// </remarks>
public static class Predicates
{
    /// <summary>Whether the item is a node.</summary>
    public static Func<XdmItem, bool> IsNode() => item => item is XdmNode;

    /// <summary>Whether the item is an element.</summary>
    public static Func<XdmItem, bool> IsElement() => NodeKindPredicate(XdmNodeKind.Element);

    /// <summary>Whether the item is an attribute.</summary>
    public static Func<XdmItem, bool> IsAttribute() => NodeKindPredicate(XdmNodeKind.Attribute);

    /// <summary>Whether the item is a text node.</summary>
    public static Func<XdmItem, bool> IsText() => NodeKindPredicate(XdmNodeKind.Text);

    /// <summary>Whether the item is a comment.</summary>
    public static Func<XdmItem, bool> IsComment() => NodeKindPredicate(XdmNodeKind.Comment);

    /// <summary>Whether the item is a processing instruction.</summary>
    public static Func<XdmItem, bool> IsProcessingInstruction() => NodeKindPredicate(XdmNodeKind.ProcessingInstruction);

    /// <summary>Whether the item is a document node.</summary>
    public static Func<XdmItem, bool> IsDocument() => NodeKindPredicate(XdmNodeKind.Document);

    /// <summary>Whether the item is a namespace node.</summary>
    public static Func<XdmItem, bool> IsNamespace() => NodeKindPredicate(XdmNodeKind.Namespace);

    /// <summary>Whether the item is an atomic value.</summary>
    public static Func<XdmItem, bool> IsAtomic() => item => item is XdmAtomicValue;

    /// <summary>Whether the item is a function item (including maps and arrays).</summary>
    public static Func<XdmItem, bool> IsFunction() => item => item is XdmFunctionItem;

    /// <summary>Whether the item is a map.</summary>
    public static Func<XdmItem, bool> IsMap() => item => item is XdmMap;

    /// <summary>Whether the item is an array.</summary>
    public static Func<XdmItem, bool> IsArray() => item => item is XdmArray;

    /// <summary>Whether a step from the item gives nothing.</summary>
    /// <param name="step">The step.</param>
    public static Func<XdmItem, bool> Empty<T>(Step<T> step)
        where T : XdmItem =>
        item => !HasAny((step ?? throw new ArgumentNullException(nameof(step))).Apply(item));

    /// <summary>The opposite of a condition.</summary>
    /// <param name="condition">The condition.</param>
    public static Func<T, bool> Not<T>(Func<T, bool> condition)
    {
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
        return item => !condition(item);
    }

    /// <summary>Whether a step from the item gives something.</summary>
    /// <param name="step">The step.</param>
    public static Func<XdmItem, bool> Exists<T>(Step<T> step)
        where T : XdmItem =>
        item => HasAny((step ?? throw new ArgumentNullException(nameof(step))).Apply(item));

    /// <summary>Whether the node has a name with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public static Func<XdmNode, bool> HasName(string uri, string localName)
    {
        var nsUri = NamespaceUri.Of(uri);
        return item =>
        {
            var name = item.NodeName;
            return name is not null && name.LocalName == localName && name.NamespaceUri.Equals(nsUri);
        };
    }

    /// <summary>Whether the node has a name.</summary>
    /// <param name="name">The name.</param>
    public static Func<XdmNode, bool> HasName(QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        return item =>
        {
            var nodeName = item.NodeName;
            return nodeName is not null
                   && ReferenceEquals(nodeName.NamespaceUri, name.NamespaceUri)
                   && nodeName.LocalName == name.LocalName;
        };
    }

    /// <summary>Whether the node has a local name ("" for a node with no name).</summary>
    /// <param name="localName">The local name.</param>
    public static Func<XdmNode, bool> HasLocalName(string localName)
    {
        if (localName is null)
        {
            throw new ArgumentNullException(nameof(localName));
        }
        if (localName.Length == 0)
        {
            return item => item.NodeName is null;
        }
        return item => item.NodeName is { } name && name.LocalName == localName;
    }

    /// <summary>Whether the node has a name in a namespace.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    public static Func<XdmNode, bool> HasNamespace(string uri)
    {
        var nsUri = NamespaceUri.Of(uri);
        return item => item.NodeName is { } name && name.NamespaceUri.Equals(nsUri);
    }

    /// <summary>Whether the node has an attribute in no namespace.</summary>
    /// <param name="local">The attribute's local name.</param>
    public static Func<XdmNode, bool> HasAttribute(string local) => item => item.GetAttributeValue(local) is not null;

    /// <summary>Whether the node has an attribute.</summary>
    /// <param name="uri">The attribute's namespace URI.</param>
    /// <param name="local">The attribute's local name.</param>
    public static Func<XdmNode, bool> HasAttribute(string uri, string local) =>
        item => item.GetAttributeValue(new QName(NamespaceUri.Of(uri), local)) is not null;

    /// <summary>Whether the node has an attribute.</summary>
    /// <param name="name">The attribute's name.</param>
    public static Func<XdmNode, bool> HasAttribute(QName name) => item => item.GetAttributeValue(name) is not null;

    /// <summary>Whether the node has an attribute in no namespace with a value.</summary>
    /// <param name="local">The attribute's local name.</param>
    /// <param name="value">The value.</param>
    public static Func<XdmNode, bool> AttributeEq(string local, string value) =>
        item => value == item.GetAttributeValue(local) && value is not null;

    /// <summary>Whether the node has an attribute with a value.</summary>
    /// <param name="uri">The attribute's namespace URI.</param>
    /// <param name="local">The attribute's local name.</param>
    /// <param name="value">The value.</param>
    public static Func<XdmNode, bool> AttributeEq(string uri, string local, string value) =>
        item => value is not null && value == item.GetAttributeValue(new QName(NamespaceUri.Of(uri), local));

    /// <summary>Whether the node has an attribute with a value.</summary>
    /// <param name="name">The attribute's name.</param>
    /// <param name="value">The value.</param>
    public static Func<XdmNode, bool> AttributeEq(QName name, string value) =>
        item => value is not null && value == item.GetAttributeValue(name);

    /// <summary>Whether the item matches an item type.</summary>
    /// <param name="type">The type.</param>
    public static Func<XdmItem, bool> HasType(XdmItemType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        return type.Matches;
    }

    /// <summary>Whether some item a step gives satisfies a condition.</summary>
    /// <param name="step">The step.</param>
    /// <param name="condition">The condition.</param>
    public static Func<XdmItem, bool> Some<T>(Step<T> step, Func<T, bool> condition)
        where T : XdmItem =>
        item => AnyMatch(step.Apply(item), condition);

    /// <summary>Whether every item a step gives satisfies a condition.</summary>
    /// <param name="step">The step.</param>
    /// <param name="condition">The condition.</param>
    public static Func<XdmItem, bool> Every<T>(Step<T> step, Func<T, bool> condition)
        where T : XdmItem =>
        item => AllMatch(step.Apply(item), condition);

    /// <summary>Whether an atomic value is the same map key as another (XPath 4.0's rules).</summary>
    /// <param name="value">The other value.</param>
    public static Func<XdmAtomicValue, bool> Eq(XdmAtomicValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var k2 = value.UnderlyingValue.AsMapKey(40)!;
        return item => item.UnderlyingValue.AsMapKey(40)!.Equals(k2);
    }

    /// <summary>Whether the item's string value is a string.</summary>
    /// <param name="value">The string.</param>
    public static Func<XdmItem, bool> Eq(string value) => item => item.StringValue == value;

    /// <summary>Whether a .NET regular expression matches part of the item's string value.</summary>
    /// <param name="regex">The regular expression.</param>
    public static Func<XdmItem, bool> MatchesRegex(string regex)
    {
        var re = new System.Text.RegularExpressions.Regex(regex);
        return item => re.IsMatch(item.StringValue);
    }

    /// <summary>Whether some item a step gives has a string value.</summary>
    /// <param name="step">The step.</param>
    /// <param name="value">The string.</param>
    public static Func<XdmItem, bool> Eq<T>(Step<T> step, string value)
        where T : XdmItem =>
        Some(step, Eq(value));

    private static Func<XdmItem, bool> NodeKindPredicate(XdmNodeKind kind) =>
        item => item is XdmNode node && node.NodeKind == kind;

    private static bool HasAny<T>(IEnumerable<T> items)
    {
        using var e = items.GetEnumerator();
        return e.MoveNext();
    }

    // The Java's anyMatch.
    private static bool AnyMatch<T>(IEnumerable<T> items, Func<T, bool> condition)
    {
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
        foreach (var t in items)
        {
            if (condition(t))
            {
                return true;
            }
        }
        return false;
    }

    // The Java's allMatch.
    private static bool AllMatch<T>(IEnumerable<T> items, Func<T, bool> condition)
    {
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
        foreach (var t in items)
        {
            if (!condition(t))
            {
                return false;
            }
        }
        return true;
    }
}
