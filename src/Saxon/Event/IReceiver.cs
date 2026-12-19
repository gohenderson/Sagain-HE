// Ported from net/sf/saxon/event/Receiver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// Saxon's push interface for a stream of events that describes a tree (start of document,
/// start of element with its attributes and namespaces, text, end of element and so on), and,
/// for some receivers, a sequence of items. Parsers, tree builders, serializers and the
/// instructions that build trees all talk to each other through it. (Java <c>Receiver</c>.)
/// </summary>
/// <remarks>
/// <para>
/// Events come in this order: <see cref="Open"/>, then a document or element and its
/// content, then <see cref="Close"/>. Elements nest as they do in XML, and an element's
/// attributes and namespaces come with its start event. Each method may throw an
/// <see cref="Trans.XPathException"/>.
/// </para>
/// <para>
/// The Java interface extends JAXP's <c>Result</c>, which gives it <see cref="SystemId"/>.
/// Its default methods are in <see cref="ReceiverDefaults"/> for implementations to call
/// (.NET Framework can't run default interface methods).
/// </para>
/// </remarks>
internal interface IReceiver
{
    /// <summary>The pipeline this receiver belongs to.</summary>
    PipelineConfiguration PipelineConfiguration { get; set; }

    /// <summary>The system identifier of the output, if any (Java <c>Result.setSystemId</c>).</summary>
    string? SystemId { get; set; }

    /// <summary>Starts the stream of events.</summary>
    void Open();

    /// <summary>Starts a document node.</summary>
    /// <param name="properties">Options, as <see cref="ReceiverOption"/> flags.</param>
    void StartDocument(int properties);

    /// <summary>Ends the document node.</summary>
    void EndDocument();

    /// <summary>Records an unparsed entity declared in the document's DTD.</summary>
    /// <param name="name">The entity's name.</param>
    /// <param name="systemId">Its system identifier (a URI).</param>
    /// <param name="publicId">Its public identifier, or null.</param>
    void SetUnparsedEntity(string name, string systemId, string? publicId);

    /// <summary>Starts an element, with its attributes and in-scope namespaces.</summary>
    /// <param name="elemName">The element's name.</param>
    /// <param name="type">Its type annotation (<see cref="Untyped"/> when there is none).</param>
    /// <param name="attributes">Its attributes.</param>
    /// <param name="namespaces">Its in-scope namespaces.</param>
    /// <param name="location">Where it is in the source, for diagnostics.</param>
    /// <param name="properties">Options, as <see cref="ReceiverOption"/> flags.</param>
    void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
        ILocation location, int properties);

    /// <summary>Ends the innermost open element.</summary>
    void EndElement();

    /// <summary>Character data.</summary>
    /// <param name="chars">The characters.</param>
    /// <param name="location">Where they are in the source.</param>
    /// <param name="properties">Options, as <see cref="ReceiverOption"/> flags.</param>
    void Characters(UnicodeString chars, ILocation location, int properties);

    /// <summary>A processing instruction.</summary>
    /// <param name="name">Its target.</param>
    /// <param name="data">Its content, with leading whitespace removed.</param>
    /// <param name="location">Where it is in the source.</param>
    /// <param name="properties">Options, as <see cref="ReceiverOption"/> flags.</param>
    void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties);

    /// <summary>A comment.</summary>
    /// <param name="content">Its content.</param>
    /// <param name="location">Where it is in the source.</param>
    /// <param name="properties">Options, as <see cref="ReceiverOption"/> flags.</param>
    void Comment(UnicodeString content, ILocation location, int properties);

    /// <summary>Appends an arbitrary item to the output, for receivers that take sequences.</summary>
    /// <param name="item">The item.</param>
    /// <param name="location">Where it came from.</param>
    /// <param name="properties">Options, as <see cref="ReceiverOption"/> flags.</param>
    /// <exception cref="NotSupportedException">This receiver doesn't take items (the default).</exception>
    void Append(IItem item, ILocation location, int properties);

    /// <summary>Appends an item, copying all its namespaces (Java <c>append(Item)</c>).</summary>
    /// <param name="item">The item.</param>
    void Append(IItem item);

    /// <summary>Ends the stream of events.</summary>
    void Close();

    /// <summary>Whether this receiver keeps type annotations (if not, callers needn't supply them).</summary>
    bool UsesTypeAnnotations { get; }

    /// <summary>Whether <see cref="Append(IItem, ILocation, int)"/> does something useful.</summary>
    bool HandlesAppend { get; }
}

/// <summary>
/// The Java <c>Receiver</c> interface's default methods, for implementations of
/// <see cref="IReceiver"/> to call. (New in the port: .NET Framework can't run default
/// interface methods.)
/// </summary>
internal static class ReceiverDefaults
{
    /// <summary>Throws: a receiver takes no items unless it says otherwise.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="item">The item.</param>
    /// <param name="location">Where it came from.</param>
    /// <param name="properties">Options.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public static void Append(IReceiver receiver, IItem item, ILocation location, int properties) =>
        throw new NotSupportedException();

    /// <summary>Appends an item with no location, copying all its namespaces.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="item">The item.</param>
    public static void Append(IReceiver receiver, IItem item)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.Append(item, Loc.None, ReceiverOption.AllNamespaces);
    }
}
