// New in the port: the result document handler of SaxonCS's published API, a delegate where
// the Java has the lib.ResultDocumentResolver interface (IResultDocumentResolver).
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>Gives the destination for a secondary result (<c>xsl:result-document</c>).</summary>
/// <param name="href">The <c>href</c> attribute, as written (possibly relative or empty).</param>
/// <param name="baseUri">The base output URI to resolve it against, or null.</param>
/// <returns>The destination.</returns>
public delegate IDestination ResultDocumentHandler(string href, Uri? baseUri);
