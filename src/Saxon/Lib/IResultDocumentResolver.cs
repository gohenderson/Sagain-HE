// Ported from net/sf/saxon/lib/ResultDocumentResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Event;
using Sagain.Expr;
using Sagain.Serialize;

namespace Sagain.Lib;

/// <summary>
/// Decides where each secondary result of <c>xsl:result-document</c> goes. Set one on
/// <see cref="Trans.XsltController.ResultDocumentResolver"/>; the default is
/// <see cref="StandardResultDocumentResolver"/>.
/// </summary>
internal interface IResultDocumentResolver
{
    /// <summary>A receiver for a secondary result, to be opened, written and closed by the caller.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="href">The <c>href</c> attribute, already converted from an IRI to a URI; empty
    /// for the base output URI.</param>
    /// <param name="baseUri">The URI to resolve <paramref name="href"/> against: the base output URI, or
    /// null if it's unknown.</param>
    /// <param name="properties">The serialization parameters.</param>
    /// <returns>The receiver. If its system ID is null, it's set to the resolved URI.</returns>
    /// <exception cref="Trans.XPathException">The destination can't be written.</exception>
    IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties);
}
