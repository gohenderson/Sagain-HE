// Ported from net/sf/saxon/lib/ModuleURIResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// Finds the library modules for an XQuery <c>import module</c> declaration, from the module
/// namespace and the location hints. (Java <c>ModuleURIResolver</c>.)
/// </summary>
internal interface IModuleUriResolver
{
    /// <summary>Finds the library modules for a module namespace.</summary>
    /// <param name="moduleUri">The module namespace.</param>
    /// <param name="baseUri">The base URI of the importing module, for resolving relative hints.</param>
    /// <param name="locations">The location hints given in the import, made absolute; maybe none.</param>
    /// <returns>
    /// A source for each module, which has a stream or a reader, and preferably a system ID; an
    /// empty array if there are none; or null to let the standard resolver try.
    /// </returns>
    /// <exception cref="XPathException">The modules can't be found or read (<c>XQST0059</c>).</exception>
    StreamSource[]? Resolve(string? moduleUri, string? baseUri, string[] locations);
}
