// Ported from net/sf/saxon/lib/ResourceResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// Finds a resource (a document, a text file, a stylesheet module, a schema, …) from a
/// <see cref="ResourceRequest"/>.
/// </summary>
internal interface IResourceResolver
{
    /// <summary>Finds the resource.</summary>
    /// <param name="request">What is wanted, and what for.</param>
    /// <returns>The resource, or null to let the next resolver (in the end the
    /// <see cref="DirectResourceResolver"/>) try.</returns>
    /// <exception cref="XPathException">The resource can't be had.</exception>
    Source? Resolve(ResourceRequest request);
}
