// Ported from net/sf/saxon/type/ComplexVariety.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>The variety of a complex type's content.</summary>
public enum ComplexVariety
{
    /// <summary>No content.</summary>
    Empty,

    /// <summary>Simple content: text of a simple type.</summary>
    Simple,

    /// <summary>Elements only, with no text.</summary>
    ElementOnly,

    /// <summary>Elements and text.</summary>
    Mixed,
}
