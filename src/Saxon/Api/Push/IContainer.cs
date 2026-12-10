// Ported from net/sf/saxon/s9api/push/Container.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api.Push;

/// <summary>
/// A document or element being built with the push API. Adding a child closes the element
/// added before it, if it is still open; closing a container closes its open child.
/// </summary>
public interface IContainer
{
    /// <summary>Sets the namespace of elements added by local name (<see cref="Element(string)"/>)
    /// to this container and, unless they set another, their descendants.</summary>
    /// <param name="uri">The namespace URI, or "" for no namespace.</param>
    void SetDefaultNamespace(string uri);

    /// <summary>Adds an element child.</summary>
    /// <param name="name">The element's name.</param>
    /// <returns>The element, to add its attributes and children to.</returns>
    /// <exception cref="SaxonApiException">The container is closed, or the destination fails.</exception>
    IElement Element(QName name);

    /// <summary>Adds an element child in the default namespace (<see cref="SetDefaultNamespace"/>).</summary>
    /// <param name="name">The element's local name.</param>
    /// <returns>The element, to add its attributes and children to.</returns>
    /// <exception cref="SaxonApiException">The container is closed, or the destination fails.</exception>
    IElement Element(string name);

    /// <summary>Adds a text node child; a null or empty value adds nothing.</summary>
    /// <param name="value">The text.</param>
    /// <returns>This container.</returns>
    /// <exception cref="SaxonApiException">The container is closed, or the destination fails.</exception>
    IContainer Text(string? value);

    /// <summary>Adds a comment child; a null value adds nothing.</summary>
    /// <param name="value">The comment's content.</param>
    /// <returns>This container.</returns>
    /// <exception cref="SaxonApiException">The container is closed, or the destination fails.</exception>
    IContainer Comment(string? value);

    /// <summary>Adds a processing instruction child; a null value adds nothing.</summary>
    /// <param name="name">The processing instruction's target.</param>
    /// <param name="value">Its content.</param>
    /// <returns>This container.</returns>
    /// <exception cref="SaxonApiException">The container is closed, or the destination fails.</exception>
    IContainer ProcessingInstruction(string name, string? value);

    /// <summary>Closes the container (ends the element or document). Closing it again does nothing.</summary>
    /// <exception cref="SaxonApiException">The destination fails, or a well-formed document has no element.</exception>
    void Close();
}
