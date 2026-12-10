// Ported from net/sf/saxon/s9api/push/Push.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api.Push;

/// <summary>
/// The push API: an application builds a document by calling methods (start a document, add
/// an element, its attributes, text, and so on), and the events go to a destination. Get one
/// from <see cref="Processor.NewPush"/>.
/// </summary>
public interface IPush
{
    /// <summary>Starts the document.</summary>
    /// <param name="wellFormed">Whether the document must be well-formed: exactly one element
    /// child, and no text outside it.</param>
    /// <returns>The document, to add its children to.</returns>
    /// <exception cref="SaxonApiException">The destination fails.</exception>
    IDocument Document(bool wellFormed);
}
