// Ported from net/sf/saxon/s9api/HostLanguage.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>The language a piece of Saxon is working for. (Java <c>HostLanguage</c>.)</summary>
public enum HostLanguage
{
    /// <summary>Not known.</summary>
    Unknown,

    /// <summary>XSLT.</summary>
    Xslt,

    /// <summary>XQuery.</summary>
    XQuery,

    /// <summary>XML Schema.</summary>
    XmlSchema,

    /// <summary>XPath.</summary>
    XPath,

    /// <summary>An XSLT pattern.</summary>
    XsltPattern,
}
