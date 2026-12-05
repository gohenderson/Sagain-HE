// Ported from net/sf/saxon/type/SchemaValidationStatus.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>How far a schema component has got through validation.</summary>
public enum SchemaValidationStatus
{
    /// <summary>Not validated.</summary>
    Unvalidated,

    /// <summary>References to other components have been resolved.</summary>
    FixedUp,

    /// <summary>Being validated.</summary>
    Validating,

    /// <summary>Validated.</summary>
    Validated,

    /// <summary>Found to be invalid.</summary>
    Invalid,

    /// <summary>Incomplete: it refers to components that are missing.</summary>
    Incomplete,
}
