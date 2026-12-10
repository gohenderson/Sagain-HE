// Ported from net/sf/saxon/s9api/push/Document.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api.Push;

/// <summary>A document node being built with the push API.</summary>
public interface IDocument : IContainer
{
    /// <summary>Adds a text node child; a null or empty value adds nothing.</summary>
    /// <param name="value">The text.</param>
    /// <returns>This document.</returns>
    /// <exception cref="SaxonApiException">The document is closed or must be well-formed, or the
    /// destination fails.</exception>
    new IDocument Text(string? value);

    /// <summary>Adds a comment child; a null value adds nothing.</summary>
    /// <param name="value">The comment's content.</param>
    /// <returns>This document.</returns>
    /// <exception cref="SaxonApiException">The document is closed, or the destination fails.</exception>
    new IDocument Comment(string? value);

    /// <summary>Adds a processing instruction child; a null value adds nothing.</summary>
    /// <param name="name">The processing instruction's target.</param>
    /// <param name="value">Its content.</param>
    /// <returns>This document.</returns>
    /// <exception cref="SaxonApiException">The document is closed, or the destination fails.</exception>
    new IDocument ProcessingInstruction(string name, string? value);
}
