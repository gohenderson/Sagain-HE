// Ported from net/sf/saxon/s9api/UnprefixedElementMatchingPolicy.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>How an unprefixed element name in a path or pattern matches namespaces.</summary>
public enum UnprefixedElementMatchingPolicy
{
    /// <summary>It matches the default element namespace (the standard rule).</summary>
    DefaultNamespace,

    /// <summary>It matches the local name in any namespace.</summary>
    AnyNamespace,

    /// <summary>It matches the default element namespace, or no namespace (XPath 4.0's rule for HTML).</summary>
    DefaultNamespaceOrNone,

    /// <summary>Not specified.</summary>
    Unspecified,
}
