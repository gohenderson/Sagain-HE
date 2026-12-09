// Ported from net/sf/saxon/query/QueryResult.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Serialize;
using Saxon.Str;
using Saxon.Tree.Iter;

namespace Saxon.Query;

/// <summary>Serializes query results.</summary>
/// <remarks>
/// Ported so far: serializing a node or a sequence to an <see cref="IUnicodeWriter"/>, which the
/// json and adaptive methods use for nodes. The Java's destinations are JAXP <c>Result</c>s;
/// <c>rewriteToDisk</c> and the other destinations aren't ported (the command line has its own).
/// </remarks>
public static class QueryResult
{
    /// <summary>The namespace of the elements that wrap a sequence (<see cref="Wrap"/>).</summary>
    public const string ResultNs = "http://saxon.sf.net/xquery-results";

    /// <summary>A document that shows a sequence: each item wrapped in an element that says what
    /// it is, in a <c>result:sequence</c> element (see <see cref="SequenceWrapper"/>).</summary>
    /// <param name="iterator">The sequence.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="Trans.XPathException">The sequence fails.</exception>
    public static INodeInfo Wrap(ISequenceIterator iterator, Configuration config)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var pipe = config.MakePipelineConfiguration();
        var builder = new Tree.Tiny.TinyBuilder(pipe) { Statistics = config.TreeStatistics.SourceDocumentStatistics };
        SendWrappedSequence(iterator, builder);
        return builder.CurrentRoot!;
    }

    /// <summary>Sends a sequence, wrapped as <see cref="Wrap"/> wraps it, to a receiver.</summary>
    /// <param name="iterator">The sequence.</param>
    /// <param name="destination">The receiver.</param>
    /// <exception cref="Trans.XPathException">The sequence fails.</exception>
    public static void SendWrappedSequence(ISequenceIterator iterator, Event.IReceiver destination)
    {
        if (iterator is null)
        {
            throw new ArgumentNullException(nameof(iterator));
        }
        Event.SequenceCopier.CopySequence(iterator, new SequenceWrapper(destination));
    }

    /// <summary>Serializes a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="destination">Where the output goes.</param>
    /// <param name="properties">The serialization parameters, which aren't checked.</param>
    /// <exception cref="Trans.XPathException">Serialization fails.</exception>
    public static void Serialize(INodeInfo node, IUnicodeWriter destination, SerializationProperties properties)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        SerializeSequence(SingletonIterator.MakeIterator(node), node.Configuration, destination, properties);
    }

    /// <summary>Serializes a sequence.</summary>
    /// <param name="iterator">The sequence.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="destination">Where the output goes.</param>
    /// <param name="properties">The serialization parameters, which aren't checked.</param>
    /// <exception cref="Trans.XPathException">Serialization fails.</exception>
    public static void SerializeSequence(ISequenceIterator iterator, Configuration config, IUnicodeWriter destination,
        SerializationProperties properties)
    {
        if (iterator is null)
        {
            throw new ArgumentNullException(nameof(iterator));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var tr = config.SerializerFactory.GetReceiver(destination, properties, config.MakePipelineConfiguration());
        // SequenceCopier.copySequence
        tr.Open();
        IItem? item;
        while ((item = iterator.Next()) is not null)
        {
            tr.Append(item);
        }
        tr.Close();
    }
}
