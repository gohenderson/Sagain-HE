// Ported from net/sf/saxon/s9api/streams/Predicates.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>The usual conditions on items, for filtering steps and sequences.</summary>
/// <remarks>
/// The Java's <c>s9api.streams.Predicates</c>, shaped as in SaxonCS's published API: each gives
/// a <see cref="Predicate{T}"/>. The Java's own shape is <see cref="Streams.Predicates"/>, which
/// these use.
/// </remarks>
public static class Predicates
{
    private static Predicate<T> P<T>(Func<T, bool> f) => new(f);

    /// <summary>Whether an item is a node.</summary>
    public static Predicate<XdmItem> IsNode() => P(Streams.Predicates.IsNode());

    /// <summary>Whether an item is an element node.</summary>
    public static Predicate<XdmItem> IsElement() => P(Streams.Predicates.IsElement());

    /// <summary>Whether an item is an attribute node.</summary>
    public static Predicate<XdmItem> IsAttribute() => P(Streams.Predicates.IsAttribute());

    /// <summary>Whether an item is a text node.</summary>
    public static Predicate<XdmItem> IsText() => P(Streams.Predicates.IsText());

    /// <summary>Whether an item is a comment node.</summary>
    public static Predicate<XdmItem> IsComment() => P(Streams.Predicates.IsComment());

    /// <summary>Whether an item is a processing instruction node.</summary>
    public static Predicate<XdmItem> IsProcessingInstruction() => P(Streams.Predicates.IsProcessingInstruction());

    /// <summary>Whether an item is a document node.</summary>
    public static Predicate<XdmItem> IsDocument() => P(Streams.Predicates.IsDocument());

    /// <summary>Whether an item is a namespace node.</summary>
    public static Predicate<XdmItem> IsNamespace() => P(Streams.Predicates.IsNamespace());

    /// <summary>Whether an item is an atomic value.</summary>
    public static Predicate<XdmItem> IsAtomic() => P(Streams.Predicates.IsAtomic());

    /// <summary>Whether an item is a function item.</summary>
    public static Predicate<XdmItem> IsFunction() => P(Streams.Predicates.IsFunction());

    /// <summary>Whether an item is a map.</summary>
    public static Predicate<XdmItem> IsMap() => P(Streams.Predicates.IsMap());

    /// <summary>Whether an item is an array.</summary>
    public static Predicate<XdmItem> IsArray() => P(Streams.Predicates.IsArray());

    /// <summary>Whether a node has a local name, in any namespace.</summary>
    /// <param name="localName">The local name.</param>
    public static Predicate<XdmNode> HasLocalName(string localName) => P(Streams.Predicates.HasLocalName(localName));

    /// <summary>Whether a node has a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    /// <param name="localName">The local name.</param>
    public static Predicate<XdmNode> HasName(string uri, string localName) => P(Streams.Predicates.HasName(uri, localName));

    /// <summary>Whether a node has a name.</summary>
    /// <param name="name">The name.</param>
    public static Predicate<XdmNode> HasName(QName name) => P(Streams.Predicates.HasName(name));

    /// <summary>Whether a node's name is in a namespace.</summary>
    /// <param name="uri">The namespace URI ("" for none).</param>
    public static Predicate<XdmNode> HasNamespace(string uri) => P(Streams.Predicates.HasNamespace(uri));

    /// <summary>Whether an element has an attribute with a local name, in no namespace.</summary>
    /// <param name="local">The attribute's local name.</param>
    public static Predicate<XdmNode> HasAttribute(string local) => P(Streams.Predicates.HasAttribute(local));

    /// <summary>Whether an element has an attribute, in no namespace, with a value.</summary>
    /// <param name="local">The attribute's local name.</param>
    /// <param name="value">The value.</param>
    public static Predicate<XdmNode> AttributeEq(string local, string value) => P(Streams.Predicates.AttributeEq(local, value));

    /// <summary>Whether an atomic value is equal to another, as <c>eq</c> compares them.</summary>
    /// <param name="value">The other value.</param>
    public static Predicate<XdmAtomicValue> Eq(XdmAtomicValue value) => P(Streams.Predicates.Eq(value));

    /// <summary>Whether an item's string value is a string.</summary>
    /// <param name="value">The string.</param>
    public static Predicate<XdmItem> Eq(string value) => P(Streams.Predicates.Eq(value));

    /// <summary>Whether some item a step gives from an item has a string value.</summary>
    /// <param name="step">The step.</param>
    /// <param name="value">The string.</param>
    /// <typeparam name="TInput">The kind of item the step takes.</typeparam>
    /// <typeparam name="TResult">The kind of item the step gives.</typeparam>
    public static Predicate<TInput> Eq<TInput, TResult>(Step<TInput, TResult> step, string value)
        where TResult : XdmItem =>
        Some(step, r => r.StringValue == value);

    /// <summary>Whether an item's string value contains a match for a regular expression (.NET syntax).</summary>
    /// <param name="regex">The regular expression.</param>
    public static Predicate<XdmItem> MatchesRegex(string regex) => P(Streams.Predicates.MatchesRegex(regex));

    /// <summary>Whether a step gives no items from an item.</summary>
    /// <param name="step">The step.</param>
    /// <typeparam name="TInput">The kind of item the step takes.</typeparam>
    /// <typeparam name="TResult">The kind of item the step gives.</typeparam>
    public static Predicate<TInput> Empty<TInput, TResult>(Step<TInput, TResult> step)
    {
        if (step is null)
        {
            throw new ArgumentNullException(nameof(step));
        }
        return item => !HasAny(step.Invoke(item));
    }

    /// <summary>Whether a step gives some items from an item.</summary>
    /// <param name="step">The step.</param>
    public static Predicate<XdmItem> Exists(Step<XdmItem, XdmItem> step)
    {
        if (step is null)
        {
            throw new ArgumentNullException(nameof(step));
        }
        return item => HasAny(step.Invoke(item));
    }

    /// <summary>Whether some item a step gives from an item satisfies a condition.</summary>
    /// <param name="step">The step.</param>
    /// <param name="condition">The condition.</param>
    /// <typeparam name="TInput">The kind of item the step takes.</typeparam>
    /// <typeparam name="TResult">The kind of item the step gives.</typeparam>
    public static Predicate<TInput> Some<TInput, TResult>(Step<TInput, TResult> step, Predicate<TResult> condition)
    {
        if (step is null)
        {
            throw new ArgumentNullException(nameof(step));
        }
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
        return item => AnyMatch(step.Invoke(item), condition);
    }

    /// <summary>Whether every item a step gives from an item satisfies a condition.</summary>
    /// <param name="step">The step.</param>
    /// <param name="condition">The condition.</param>
    /// <typeparam name="TInput">The kind of item the step takes.</typeparam>
    /// <typeparam name="TResult">The kind of item the step gives.</typeparam>
    public static Predicate<TInput> Every<TInput, TResult>(Step<TInput, TResult> step, Predicate<TResult> condition)
    {
        if (step is null)
        {
            throw new ArgumentNullException(nameof(step));
        }
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
        return item => AllMatch(step.Invoke(item), condition);
    }

    /// <summary>Whether a condition is false.</summary>
    /// <param name="condition">The condition.</param>
    /// <typeparam name="TInput">The kind of item.</typeparam>
    public static Predicate<TInput> Not<TInput>(Predicate<TInput> condition)
    {
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
        return item => !condition(item);
    }

    /// <summary>Whether all of some conditions are true.</summary>
    /// <param name="conditions">The conditions.</param>
    /// <typeparam name="T">The kind of item.</typeparam>
    public static Predicate<T> AllOf<T>(params Predicate<T>[] conditions)
    {
        if (conditions is null)
        {
            throw new ArgumentNullException(nameof(conditions));
        }
        return item => AllTrue(conditions, item);
    }

    /// <summary>Whether any of some conditions is true.</summary>
    /// <param name="conditions">The conditions.</param>
    /// <typeparam name="T">The kind of item.</typeparam>
    public static Predicate<T> AnyOf<T>(params Predicate<T>[] conditions)
    {
        if (conditions is null)
        {
            throw new ArgumentNullException(nameof(conditions));
        }
        return item => AnyTrue(conditions, item);
    }

    private static bool HasAny<T>(IEnumerable<T> items)
    {
        using var e = items.GetEnumerator();
        return e.MoveNext();
    }

    private static bool AnyMatch<T>(IEnumerable<T> items, Predicate<T> condition)
    {
        foreach (var t in items)
        {
            if (condition(t))
            {
                return true;
            }
        }
        return false;
    }

    private static bool AllMatch<T>(IEnumerable<T> items, Predicate<T> condition)
    {
        foreach (var t in items)
        {
            if (!condition(t))
            {
                return false;
            }
        }
        return true;
    }

    private static bool AllTrue<T>(Predicate<T>[] conditions, T item)
    {
        foreach (var c in conditions)
        {
            if (!c(item))
            {
                return false;
            }
        }
        return true;
    }

    private static bool AnyTrue<T>(Predicate<T>[] conditions, T item)
    {
        foreach (var c in conditions)
        {
            if (c(item))
            {
                return true;
            }
        }
        return false;
    }
}
