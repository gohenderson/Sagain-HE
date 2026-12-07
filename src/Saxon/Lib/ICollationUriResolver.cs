// Ported from net/sf/saxon/lib/CollationURIResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>
/// Turns a collation URI into a collation, for URIs that aren't built in or registered with
/// <see cref="Configuration.RegisterCollation"/>.
/// </summary>
public interface ICollationUriResolver
{
    /// <summary>The collation for an absolute URI, or null if the URI isn't recognized.</summary>
    /// <param name="collationUri">The absolute collation URI.</param>
    /// <param name="config">The configuration.</param>
    /// <exception cref="Trans.XPathException">The URI is recognized but its parameters are wrong.</exception>
    IStringCollator? Resolve(string collationUri, Configuration config);
}
