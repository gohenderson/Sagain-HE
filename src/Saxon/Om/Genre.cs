// Ported from net/sf/saxon/om/Genre.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// The genre of an item: the top-level classification of its item type (atomic value, node,
/// function, map, array or external object).
/// </summary>
public enum Genre
{
    /// <summary>Any item.</summary>
    Any,

    /// <summary>An atomic value.</summary>
    Atomic,

    /// <summary>An XML node.</summary>
    XNode,

    /// <summary>A JNode (a node in a JSON tree).</summary>
    JNode,

    /// <summary>A function item.</summary>
    Function,

    /// <summary>A map.</summary>
    Map,

    /// <summary>An array.</summary>
    Array,

    /// <summary>An external object.</summary>
    External,
}
