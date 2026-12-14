// Ported from net/sf/saxon/s9api/streams/XdmCollectors.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api.Streams;

/// <summary>
/// Collects a sequence of items into a value, a list, or a single item or string, checking how
/// many items there are.
/// </summary>
/// <remarks>
/// The Java's <c>Collector</c>s are, here, functions of an <see cref="IEnumerable{T}"/>; an
/// <c>Optional</c> result is null for none, and Java's <c>NoSuchElementException</c> is an
/// <see cref="InvalidOperationException"/>.
/// </remarks>
public static class XdmCollectors
{
    /// <summary>Thrown when a sequence has more than one item where at most one is allowed.</summary>
    [Serializable]
    public class MultipleItemException : Exception
    {
        /// <summary>Makes the exception.</summary>
        public MultipleItemException()
        {
        }

        /// <summary>Makes the exception with a message.</summary>
        /// <param name="message">The message.</param>
        public MultipleItemException(string message)
            : base(message)
        {
        }

        /// <summary>Makes the exception with a message and a cause.</summary>
        /// <param name="message">The message.</param>
        /// <param name="innerException">The cause.</param>
        public MultipleItemException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>The items as a value.</summary>
    /// <param name="items">The items.</param>
    public static XdmValue AsXdmValue(IEnumerable<XdmItem> items) => new(new List<XdmItem>(items));

    /// <summary>The items, which must be nodes, as a list.</summary>
    /// <param name="items">The items.</param>
    public static IList<XdmNode> AsListOfNodes(IEnumerable<XdmItem> items) => new List<XdmNode>(Nodes(items));

    /// <summary>The only item, which must be a node, or null if there's none.</summary>
    /// <param name="items">The items.</param>
    public static XdmNode? AsOptionalNode(IEnumerable<XdmItem> items) => (XdmNode?)AtMostOne(Nodes(items));

    /// <summary>The only item, which must be a node.</summary>
    /// <param name="items">The items.</param>
    public static XdmNode AsNode(IEnumerable<XdmItem> items) => (XdmNode)ExactlyOne(Nodes(items));

    /// <summary>The items, which must be atomic values, as a list.</summary>
    /// <param name="items">The items.</param>
    public static IList<XdmAtomicValue> AsListOfAtomic(IEnumerable<XdmItem> items) =>
        new List<XdmAtomicValue>(AtomicValues(items));

    /// <summary>The only item, which must be an atomic value, or null if there's none.</summary>
    /// <param name="items">The items.</param>
    public static XdmAtomicValue? AsOptionalAtomic(IEnumerable<XdmItem> items) =>
        (XdmAtomicValue?)AtMostOne(AtomicValues(items));

    /// <summary>The only item, which must be an atomic value.</summary>
    /// <param name="items">The items.</param>
    public static XdmAtomicValue AsAtomic(IEnumerable<XdmItem> items) =>
        (XdmAtomicValue)ExactlyOne(AtomicValues(items));

    /// <summary>The string value of the only item, or null if there's none.</summary>
    /// <param name="items">The items.</param>
    public static string? AsOptionalString(IEnumerable<XdmItem> items) => AtMostOne(items)?.StringValue;

    /// <summary>The string value of the only item.</summary>
    /// <param name="items">The items.</param>
    public static string AsString(IEnumerable<XdmItem> items) => ExactlyOne(items).StringValue;

    // Each item cast to a node as it is read.
    private static IEnumerable<XdmNode> Nodes(IEnumerable<XdmItem> items)
    {
        if (items is null)
        {
            throw new ArgumentNullException(nameof(items));
        }
        return Cast(items);

        static IEnumerable<XdmNode> Cast(IEnumerable<XdmItem> items)
        {
            foreach (var i in items)
            {
                yield return (XdmNode)i;
            }
        }
    }

    // Each item cast to an atomic value as it is read.
    private static IEnumerable<XdmAtomicValue> AtomicValues(IEnumerable<XdmItem> items)
    {
        if (items is null)
        {
            throw new ArgumentNullException(nameof(items));
        }
        return Cast(items);

        static IEnumerable<XdmAtomicValue> Cast(IEnumerable<XdmItem> items)
        {
            foreach (var i in items)
            {
                yield return (XdmAtomicValue)i;
            }
        }
    }

    private static XdmItem? AtMostOne(IEnumerable<XdmItem> items)
    {
        XdmItem? result = null;
        foreach (var item in items)
        {
            if (result is not null)
            {
                throw new MultipleItemException();
            }
            result = item;
        }
        return result;
    }

    private static XdmItem ExactlyOne(IEnumerable<XdmItem> items) =>
        AtMostOne(items) ?? throw new InvalidOperationException("No items");
}
