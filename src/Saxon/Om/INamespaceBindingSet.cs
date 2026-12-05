// Ported from net/sf/saxon/om/NamespaceBindingSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>A set of namespace bindings. (Java <c>NamespaceBindingSet</c>.)</summary>
public interface INamespaceBindingSet : IEnumerable<NamespaceBinding>
{
    /// <summary>The namespace URI bound to a prefix in this set, or null if there is none.</summary>
    NamespaceUri? GetNamespaceUri(string prefix);
}
