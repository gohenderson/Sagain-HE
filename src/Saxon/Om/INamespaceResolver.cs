// Ported from net/sf/saxon/om/NamespaceResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// Resolves namespace prefixes to namespace URIs. (Java <c>NamespaceResolver</c>.)
/// </summary>
public interface INamespaceResolver
{
    /// <summary>
    /// The namespace URI bound to a prefix, or null if it isn't bound. The empty prefix gives
    /// the default namespace if <paramref name="useDefault"/> is true, otherwise no namespace.
    /// </summary>
    NamespaceUri? GetUriForPrefix(string prefix, bool useDefault);

    /// <summary>The prefixes that are bound, including "" for the default namespace if there is one.</summary>
    IEnumerable<string> Prefixes();
}
