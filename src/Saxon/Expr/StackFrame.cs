// Ported from net/sf/saxon/expr/StackFrame.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Instruct;
using Saxon.Om;

namespace Saxon.Expr;

/// <summary>
/// The values of the local variables of a function, template or query: an array of slots,
/// with the slot manager that names them, and a stack of dynamic values.
/// </summary>
public class StackFrame
{
    private Stack<ISequence>? _dynamicStack;

    /// <summary>A stack frame.</summary>
    /// <param name="map">The slot manager, or null.</param>
    /// <param name="slots">The values.</param>
    public StackFrame(SlotManager? map, ISequence?[] slots)
    {
        StackFrameMap = map;
        Slots = slots ?? throw new ArgumentNullException(nameof(slots));
    }

    /// <summary>An immutable stack frame with no slots (Java <c>EMPTY</c>).</summary>
    public static StackFrame Empty { get; } = new(SlotManager.Empty, []);

    /// <summary>The slot manager, or null.</summary>
    public SlotManager? StackFrameMap { get; internal set; }

    /// <summary>The values of the variables, by slot (Java <c>getStackFrameValues()</c>).</summary>
#pragma warning disable CA1819 // The slots are the frame's own storage, shared by design as in the Java.
    public ISequence?[] Slots { get; set; }
#pragma warning restore CA1819

    /// <summary>A copy of the frame, with its own array of slots and dynamic stack.</summary>
    public StackFrame Copy()
    {
        var s = new StackFrame(StackFrameMap, (ISequence?[])Slots.Clone());
        if (_dynamicStack is not null)
        {
            // The Java's shallowCopy: the same values, the same one on top.
            var values = _dynamicStack.ToArray();
            Array.Reverse(values);
            s._dynamicStack = new Stack<ISequence>(values);
        }
        return s;
    }

    /// <summary>Pushes a value on the dynamic stack.</summary>
    /// <param name="value">The value.</param>
    /// <exception cref="InvalidOperationException">This is <see cref="Empty"/>.</exception>
    public void PushDynamicValue(ISequence value)
    {
        if (ReferenceEquals(this, Empty))
        {
            throw new InvalidOperationException("Immutable stack frame");
        }
        _dynamicStack ??= new Stack<ISequence>();
        _dynamicStack.Push(value);
    }

    /// <summary>Pops a value from the dynamic stack.</summary>
    public ISequence PopDynamicValue() =>
        (_dynamicStack ?? throw new InvalidOperationException("Empty dynamic stack")).Pop();

    /// <summary>Whether the dynamic stack holds a value.</summary>
    public bool HoldsDynamicValue => _dynamicStack is not null && _dynamicStack.Count > 0;
}
