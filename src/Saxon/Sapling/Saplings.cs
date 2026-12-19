// Ported from net/sf/saxon/sapling/Saplings.java and package-info.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Sapling.Dsl;
using DocumentBuilder = Sagain.Sapling.Dsl.DocumentBuilder;

namespace Sagain.Sapling;

/// <summary>
/// Methods that make sapling nodes of each kind. The <c>Sagain.Sapling</c> namespace is an API
/// for building trees: a tree under construction is held as a lightweight immutable structure, a
/// <i>sapling</i>, and when it is complete it is copied to a regular XDM tree, an
/// <see cref="XdmNode"/> or an <see cref="Om.INodeInfo"/>. <see cref="SaplingNode"/> describes
/// the API.
/// </summary>
/// <remarks>
/// The Java's lower-case method names (<c>doc</c>, <c>elem</c>, <c>pi</c>) take .NET's
/// capitals. Its DSL interfaces are the delegates <see cref="DocumentDsl"/> and
/// <see cref="ElementDsl"/>.
/// </remarks>
internal static class Saplings
{
    /// <summary>Makes a document node with no children.</summary>
    /// <returns>The new node.</returns>
    public static SaplingDocument Doc() => new();

    /// <summary>Makes a document node, built by a DSL definition.</summary>
    /// <param name="definition">The definition, which is given a builder for the document.</param>
    /// <returns>The new node.</returns>
    public static SaplingDocument Doc(DocumentDsl definition)
    {
        if (definition is null)
        {
            throw new ArgumentNullException(nameof(definition));
        }
        var document = new SaplingDocument();
        var builder = new DocumentBuilder(document);
        definition(builder);
        return builder.Result;
    }

    /// <summary>Makes a document node with a base URI and no children.</summary>
    /// <param name="baseUri">The base URI of the document.</param>
    /// <returns>The new node.</returns>
    public static SaplingDocument Doc(string? baseUri) => new(baseUri);

    /// <summary>Makes a document node with a base URI, built by a DSL definition.</summary>
    /// <param name="baseUri">The base URI of the document.</param>
    /// <param name="definition">The definition, which is given a builder for the document.</param>
    /// <returns>The new node.</returns>
    public static SaplingDocument Doc(string? baseUri, DocumentDsl definition)
    {
        if (definition is null)
        {
            throw new ArgumentNullException(nameof(definition));
        }
        var document = new SaplingDocument(baseUri);
        var builder = new DocumentBuilder(document);
        definition(builder);
        return builder.Result;
    }

    /// <summary>Makes an element node in no namespace, with no attributes or children.</summary>
    /// <param name="name">The local name. It must be an NCName, but this isn't checked.</param>
    /// <returns>The new node.</returns>
    public static SaplingElement Elem(string name) => new(name);

    /// <summary>Makes an element node, in a namespace or not, with no attributes or
    /// children.</summary>
    /// <param name="qName">The element's name. Its parts aren't checked.</param>
    /// <returns>The new node.</returns>
    public static SaplingElement Elem(QName qName) => new(qName);

    /// <summary>Makes an element node in no namespace, built by a DSL definition.</summary>
    /// <param name="name">The local name. It must be an NCName, but this isn't checked.</param>
    /// <param name="definition">The definition, which is given a builder that adds the
    /// element's attributes, namespaces and children.</param>
    /// <returns>The new node.</returns>
    public static SaplingElement Elem(string name, ElementDsl definition)
    {
        if (definition is null)
        {
            throw new ArgumentNullException(nameof(definition));
        }
        var element = new SaplingElement(name);
        var builder = new ElementBuilder(element);
        definition(builder);
        return builder.Result;
    }

    /// <summary>Makes an element node, in a namespace or not, built by a DSL definition.</summary>
    /// <param name="qName">The element's name. Its parts aren't checked.</param>
    /// <param name="definition">The definition, which is given a builder that adds the
    /// element's attributes, namespaces and children.</param>
    /// <returns>The new node.</returns>
    public static SaplingElement Elem(QName qName, ElementDsl definition)
    {
        if (definition is null)
        {
            throw new ArgumentNullException(nameof(definition));
        }
        var element = new SaplingElement(qName);
        var builder = new ElementBuilder(element);
        definition(builder);
        return builder.Result;
    }

    /// <summary>Makes a text node.</summary>
    /// <param name="value">The string value.</param>
    /// <returns>The new node.</returns>
    public static SaplingText Text(string value) => new(value);

    /// <summary>Makes a comment node.</summary>
    /// <param name="value">The string value. It must not contain "--", but this isn't
    /// checked.</param>
    /// <returns>The new node.</returns>
    public static SaplingComment Comment(string value) => new(value);

    /// <summary>Makes a processing instruction node.</summary>
    /// <param name="target">The target (name). It must be an NCName, but this isn't checked.</param>
    /// <param name="data">The string value. It must not contain <c>?&gt;</c>, but this isn't
    /// checked.</param>
    /// <returns>The new node.</returns>
    public static SaplingProcessingInstruction Pi(string target, string data) => new(target, data);
}
