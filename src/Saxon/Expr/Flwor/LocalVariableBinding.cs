// Ported from net/sf/saxon/expr/flwor/LocalVariableBinding.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>
/// A local variable bound by something other than its own expression: here, the position
/// variable of a <c>for</c> expression (<c>for $x at $p in ...</c>).
/// </summary>
internal class LocalVariableBinding : ILocalBinding
{
    private int _refCount;

    /// <summary>Creates the binding.</summary>
    /// <param name="name">The variable's name.</param>
    /// <param name="type">Its declared type.</param>
    public LocalVariableBinding(StructuredQName name, SequenceType type)
    {
        VariableQName = name ?? throw new ArgumentNullException(nameof(name));
        RequiredType = type ?? throw new ArgumentNullException(nameof(type));
    }

    /// <summary>A copy of the binding.</summary>
    public LocalVariableBinding Copy() => new(VariableQName, RequiredType) { SlotNumber = SlotNumber, _refCount = _refCount };

    /// <summary>The variable's name.</summary>
    public StructuredQName VariableQName { get; set; }

    /// <summary>The variable's declared type.</summary>
    public SequenceType RequiredType { get; set; }

    /// <summary>Roughly how many times the variable is referenced (a reference in a loop counts 10).</summary>
    public int NominalReferenceCount => _refCount;

    /// <summary>Records a reference to the variable.</summary>
    /// <param name="reference">The reference.</param>
    /// <param name="isLoopingReference">Whether it's in a loop.</param>
    public void AddReference(VariableReference reference, bool isLoopingReference)
    {
        if (_refCount != FilterExpression.Filtered)
        {
            _refCount += isLoopingReference ? 10 : 1;
        }
    }

    /// <summary>Marks the variable as used in a filter that would benefit from an index.</summary>
    public void SetIndexedVariable() => _refCount = FilterExpression.Filtered;

    /// <summary>Whether the variable is used in a filter that would benefit from an index.</summary>
    public bool IsIndexedVariable => _refCount == FilterExpression.Filtered;

    /// <summary>The variable's slot number in the stack frame (-999 until allocated).</summary>
    public int SlotNumber { get; set; } = -999;

    /// <summary>The variable's slot number in the stack frame.</summary>
    public int LocalSlotNumber => SlotNumber;

    /// <summary>The variable's value, from its slot.</summary>
    /// <param name="context">The dynamic context.</param>
    public ISequence EvaluateVariable(IXPathContext context) =>
        (context ?? throw new ArgumentNullException(nameof(context))).EvaluateLocalVariable(SlotNumber)!;

    /// <summary>False: the variable can't be assigned to.</summary>
    public bool IsAssignable => false;

    /// <summary>False: the variable is local.</summary>
    public bool IsGlobal => false;
}
