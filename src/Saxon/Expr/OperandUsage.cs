// Ported from net/sf/saxon/expr/OperandUsage.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr;

/// <summary>How an expression uses an operand's value (the streamability analysis's categories).</summary>
public enum OperandUsage
{
    /// <summary>The value is atomized or otherwise consumed.</summary>
    Absorption,

    /// <summary>Only properties of the value are looked at, such as its type or count.</summary>
    Inspection,

    /// <summary>The value is passed on unchanged.</summary>
    Transmission,

    /// <summary>The value's nodes are navigated from.</summary>
    Navigation,
}
