// Ported from net/sf/saxon/trans/Visibility.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trans;

/// <summary>The visibility of a component in a package (XSLT 3.0's <c>visibility</c> attribute).</summary>
public enum Visibility
{
    /// <summary><c>public</c>.</summary>
    Public,

    /// <summary><c>private</c>.</summary>
    Private,

    /// <summary><c>final</c>.</summary>
    Final,

    /// <summary><c>abstract</c>.</summary>
    Abstract,

    /// <summary><c>hidden</c>: not visible, and not overridable.</summary>
    Hidden,

    /// <summary>Not yet known.</summary>
    Undefined,
}
