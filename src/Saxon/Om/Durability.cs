// Ported from net/sf/saxon/om/Durability.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>How long a node is expected to last, as a hint for caching. (Java <c>Durability</c>.)</summary>
public enum Durability
{
    /// <summary>A node in a tree that lasts, such as a source document.</summary>
    Lasting,

    /// <summary>A node in a temporary tree, such as one built for a variable.</summary>
    Temporary,

    /// <summary>A node that's thrown away as soon as it's been read, as in streaming.</summary>
    Fleeting,

    /// <summary>A node in a tree that can change.</summary>
    Mutable,

    /// <summary>Not known.</summary>
    Undefined,
}
