// Ported from net/sf/saxon/type/AtomicMetadata.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Type;

/// <summary>What an atomic value carries besides its value: its type.</summary>
internal interface IAtomicMetadata
{
    /// <summary>The atomic type.</summary>
    IAtomicType Type { get; }

    /// <summary>The label: a map of extra properties, or null for none. (Java <c>getLabel()</c>.)</summary>
    Ma.Map.MapItem? Label { get; }
}
