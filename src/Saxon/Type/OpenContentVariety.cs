// Ported from net/sf/saxon/type/OpenContentVariety.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Type;

/// <summary>The open content mode of a complex type (XSD 1.1 <c>xs:openContent</c>).</summary>
internal enum OpenContentVariety
{
    /// <summary>The type has no open content.</summary>
    Absent,

    /// <summary><c>mode="none"</c>.</summary>
    None,

    /// <summary><c>mode="interleave"</c>.</summary>
    Interleave,

    /// <summary><c>mode="suffix"</c>.</summary>
    Suffix,
}
