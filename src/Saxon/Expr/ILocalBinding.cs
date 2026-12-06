// Ported from net/sf/saxon/expr/LocalBinding.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr;

/// <summary>A binding of a local variable, which has a slot in the stack frame.</summary>
public interface ILocalBinding : IBinding
{
    /// <summary>The variable's slot number.</summary>
    int LocalSlotNumber { get; }

    /// <summary>Marks the variable as indexed (its value is kept in an index for faster filtering).</summary>
    void SetIndexedVariable();

    /// <summary>Whether the variable is indexed.</summary>
    bool IsIndexedVariable { get; }
}
