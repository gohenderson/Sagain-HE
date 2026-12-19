// Ported from net/sf/saxon/expr/instruct/Bindery.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Expr.Instruct;

/// <summary>The values of a package's global variables and parameters, for one evaluation.</summary>
/// <remarks>
/// The Java marks a variable whose evaluation failed by storing a <c>FailureValue</c> (an
/// <c>ObjectValue</c> wrapping the error) as its value; the port keeps the error beside the
/// values (<see cref="SetFailure"/> and <see cref="GetFailure"/>).
/// </remarks>
internal sealed class Bindery
{
    private readonly IGroundedValue?[] _globals;
    private readonly XPathException?[] _failures;
    private readonly object _lock = new();

    /// <summary>A bindery for a package's global variables.</summary>
    /// <param name="pack">The package.</param>
    public Bindery(PackageData pack)
    {
        var map = (pack ?? throw new ArgumentNullException(nameof(pack))).GlobalSlotManager ?? SlotManager.Empty;
        _globals = new IGroundedValue?[map.NumberOfVariables + 1];
        _failures = new XPathException?[_globals.Length];
    }

    /// <summary>Sets a global variable's value.</summary>
    /// <param name="binding">The variable.</param>
    /// <param name="value">The value.</param>
    public void SetGlobalVariable(GlobalVariable binding, IGroundedValue value) =>
        _globals[(binding ?? throw new ArgumentNullException(nameof(binding))).BinderySlotNumber] = value;

    /// <summary>
    /// Saves a global variable's value, unless another thread got there first, in which case
    /// that value is kept.
    /// </summary>
    /// <param name="binding">The variable.</param>
    /// <param name="value">The value.</param>
    /// <returns>The value the variable has.</returns>
    public IGroundedValue SaveGlobalVariableValue(GlobalVariable binding, IGroundedValue value)
    {
        var slot = (binding ?? throw new ArgumentNullException(nameof(binding))).BinderySlotNumber;
        lock (_lock)
        {
            return _globals[slot] ??= value;
        }
    }

    /// <summary>Sets the value in a slot.</summary>
    /// <param name="slot">The slot.</param>
    /// <param name="value">The value.</param>
    public void SetGlobalVariableValue(int slot, IGroundedValue? value) => _globals[slot] = value;

    /// <summary>A global variable's value, or null if it hasn't been evaluated.</summary>
    /// <param name="binding">The variable.</param>
    public IGroundedValue? GetGlobalVariableValue(GlobalVariable binding) =>
        _globals[(binding ?? throw new ArgumentNullException(nameof(binding))).BinderySlotNumber];

    /// <summary>The value in a slot, or null.</summary>
    /// <param name="slot">The slot.</param>
    public IGroundedValue? GetGlobalVariable(int slot) => _globals[slot];

    /// <summary>The lock that keeps threads evaluating a variable to one value.</summary>
    internal object SyncRoot => _lock;

    /// <summary>Records that evaluating a global variable failed, so that later references fail at once.</summary>
    /// <param name="binding">The variable.</param>
    /// <param name="error">The error.</param>
    public void SetFailure(GlobalVariable binding, XPathException error) =>
        _failures[(binding ?? throw new ArgumentNullException(nameof(binding))).BinderySlotNumber] = error;

    /// <summary>The error from evaluating a global variable, if it failed.</summary>
    /// <param name="binding">The variable.</param>
    public XPathException? GetFailure(GlobalVariable binding) =>
        _failures[(binding ?? throw new ArgumentNullException(nameof(binding))).BinderySlotNumber];
}
