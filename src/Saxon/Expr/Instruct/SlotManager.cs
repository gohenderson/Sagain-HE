// Ported from net/sf/saxon/expr/instruct/SlotManager.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Expr.Instruct;

/// <summary>
/// Allocates the slots of a stack frame to local variables, and remembers their names.
/// </summary>
/// <remarks><c>showStackFrame</c>, which does nothing, isn't ported.</remarks>
internal class SlotManager
{
    private readonly List<StructuredQName> _variableMap;

    /// <summary>A slot manager with no slots (Java <c>EMPTY</c>).</summary>
    public static SlotManager Empty { get; } = new(0);

    /// <summary>A slot manager with no slots yet.</summary>
    public SlotManager()
    {
        _variableMap = [];
    }

    /// <summary>A slot manager with a number of slots already.</summary>
    /// <param name="n">The number of slots.</param>
    public SlotManager(int n)
    {
        NumberOfVariables = n;
        _variableMap = new List<StructuredQName>(n);
    }

    /// <summary>The number of slots.</summary>
    public int NumberOfVariables { get; set; }

    /// <summary>Allocates the next slot to a variable.</summary>
    /// <param name="qName">The variable's name.</param>
    /// <param name="binding">The variable (unused here; Saxon-EE uses it).</param>
    /// <returns>The slot number.</returns>
    public virtual int AllocateSlotNumber(StructuredQName qName, ILocalBinding? binding)
    {
        _variableMap.Add(qName);
        return NumberOfVariables++;
    }

    /// <summary>The names of the variables, by slot.</summary>
    public IReadOnlyList<StructuredQName> VariableMap => _variableMap;
}
