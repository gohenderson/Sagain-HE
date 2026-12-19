// Ported from net/sf/saxon/lib/CollectionFinder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;

namespace Sagain.Lib;

/// <summary>
/// Finds the collection for a collection URI, for <c>fn:collection</c> and
/// <c>fn:uri-collection</c>. (Java <c>CollectionFinder</c>, a functional interface.)
/// </summary>
/// <param name="context">The dynamic context.</param>
/// <param name="collectionUri">The absolute collection URI.</param>
/// <returns>The collection, or null if there is none (an empty collection for
/// <c>fn:collection</c>, an error for <c>fn:uri-collection</c>).</returns>
/// <exception cref="Trans.XPathException">The collection can't be found.</exception>
internal delegate IResourceCollection? CollectionFinder(IXPathContext context, string collectionUri);
