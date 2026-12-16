// Ported from net/sf/saxon/lib/Resource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// A resource in a collection: the result of <c>fn:collection</c> is the items of a
/// collection's resources. (Java <c>Resource</c>.)
/// </summary>
internal interface IResource
{
    /// <summary>The URI of the resource.</summary>
    string? ResourceUri { get; }

    /// <summary>The resource as an item: a document node, a string, a binary value, a map...</summary>
    /// <returns>The item, or null when a failure is to be ignored.</returns>
    /// <exception cref="XPathException">The resource can't be read or parsed.</exception>
    IItem? GetItem();

    /// <summary>The media type of the resource, if known.</summary>
    string? ContentType { get; }
}
