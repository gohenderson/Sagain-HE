// Ported from net/sf/saxon/s9api/push/Element.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api.Push;

/// <summary>An element node being built with the push API. Attributes and namespaces come
/// before its children.</summary>
public interface IElement : IContainer
{
    /// <summary>Adds an attribute; a null value adds nothing.</summary>
    /// <param name="name">The attribute's name.</param>
    /// <param name="value">Its value.</param>
    /// <returns>This element.</returns>
    /// <exception cref="SaxonApiException">The element has children already, or the destination fails.</exception>
    IElement Attribute(QName name, string? value);

    /// <summary>Adds an attribute in no namespace; a null value adds nothing.</summary>
    /// <param name="name">The attribute's local name.</param>
    /// <param name="value">Its value.</param>
    /// <returns>This element.</returns>
    /// <exception cref="SaxonApiException">The element has children already, or the destination fails.</exception>
    IElement Attribute(string name, string? value);

    /// <summary>Adds a namespace binding.</summary>
    /// <param name="prefix">The prefix, or "" for the default namespace.</param>
    /// <param name="uri">The namespace URI.</param>
    /// <returns>This element.</returns>
    /// <exception cref="SaxonApiException">The element has children already, or the binding
    /// conflicts with the element's name.</exception>
    IElement Namespace(string prefix, string uri);

    /// <summary>Adds a text node child; a null or empty value adds nothing.</summary>
    /// <param name="value">The text.</param>
    /// <returns>This element.</returns>
    /// <exception cref="SaxonApiException">The element is closed, or the destination fails.</exception>
    new IElement Text(string? value);

    /// <summary>Adds a comment child; a null value adds nothing.</summary>
    /// <param name="value">The comment's content.</param>
    /// <returns>This element.</returns>
    /// <exception cref="SaxonApiException">The element is closed, or the destination fails.</exception>
    new IElement Comment(string? value);

    /// <summary>Adds a processing instruction child; a null value adds nothing.</summary>
    /// <param name="name">The processing instruction's target.</param>
    /// <param name="value">Its content.</param>
    /// <returns>This element.</returns>
    /// <exception cref="SaxonApiException">The element is closed, or the destination fails.</exception>
    new IElement ProcessingInstruction(string name, string? value);
}
