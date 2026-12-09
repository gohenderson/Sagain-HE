// Ported from net/sf/saxon/s9api/XdmNodeKind.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>The kinds of node.</summary>
public enum XdmNodeKind
{
    /// <summary>A document node.</summary>
    Document,

    /// <summary>An element node.</summary>
    Element,

    /// <summary>An attribute node.</summary>
    Attribute,

    /// <summary>A text node.</summary>
    Text,

    /// <summary>A comment node.</summary>
    Comment,

    /// <summary>A processing instruction node.</summary>
    ProcessingInstruction,

    /// <summary>A namespace node.</summary>
    Namespace,
}
