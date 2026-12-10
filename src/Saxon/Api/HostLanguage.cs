// Ported from net/sf/saxon/s9api/HostLanguage.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>The language a piece of Saxon is working for. (Java <c>HostLanguage</c>; the members have the Java's and SaxonCS's names.)</summary>
#pragma warning disable CA1707 // Named as in SaxonCS (and the Java)
public enum HostLanguage
{
    /// <summary>Not known.</summary>
    UNKNOWN,

    /// <summary>XSLT.</summary>
    XSLT,

    /// <summary>XQuery.</summary>
    XQUERY,

    /// <summary>XML Schema.</summary>
    XML_SCHEMA,

    /// <summary>XPath.</summary>
    XPATH,

    /// <summary>An XSLT pattern.</summary>
    XSLT_PATTERN,
}
#pragma warning restore CA1707
