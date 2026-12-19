// Ported from net/sf/saxon/lib/TraceListener.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// Receives trace events while a stylesheet or query runs: entering and leaving instructions,
/// components and expressions compiled for tracing, the item being processed, and template
/// rule searches.
/// </summary>
/// <remarks>
/// .NET Framework has no default interface methods, so each listener implements every member
/// (the Java's defaults do nothing, and <c>checkpoint</c> returns null).
/// </remarks>
internal interface ITraceListener
{
    /// <summary>Sets where the listener writes its output.</summary>
    /// <param name="stream">The logger.</param>
    void SetOutputDestination(Logger stream);

    /// <summary>Called when a transformation or query starts.</summary>
    /// <param name="controller">Its controller.</param>
    void Open(Controller controller);

    /// <summary>Called when a transformation or query ends.</summary>
    void Close();

    /// <summary>Called when an instruction, expression or component is entered.</summary>
    /// <param name="instruction">What is entered.</param>
    /// <param name="properties">Its properties of interest (see <see cref="ITraceable.GatherProperties"/>).</param>
    /// <param name="context">The dynamic context.</param>
    void Enter(ITraceable instruction, IDictionary<string, object?> properties, IXPathContext context);

    /// <summary>Called when an instruction, expression or component is left.</summary>
    /// <param name="instruction">What is left.</param>
    void Leave(ITraceable instruction);

    /// <summary>Called when an item becomes the context item (as a template rule is applied to it).</summary>
    /// <param name="currentItem">The item.</param>
    void StartCurrentItem(IItem currentItem);

    /// <summary>Called when an item stops being the context item.</summary>
    /// <param name="currentItem">The item.</param>
    void EndCurrentItem(IItem currentItem);

    /// <summary>Called at the start of <c>xsl:try</c>, to record the state to go back to if it
    /// catches an error.</summary>
    /// <returns>Anything; it is given back to <see cref="Recover"/>.</returns>
    object? Checkpoint();

    /// <summary>Called when <c>xsl:try</c> catches an error.</summary>
    /// <param name="checkpoint">What <see cref="Checkpoint"/> returned.</param>
    /// <param name="err">The error.</param>
    void Recover(object? checkpoint, XPathException err);

    /// <summary>Called before a template rule is searched for.</summary>
    void StartRuleSearch();

    /// <summary>Called after a template rule is searched for.</summary>
    /// <param name="rule">The rule found, or the mode's built-in rule set.</param>
    /// <param name="mode">The mode.</param>
    /// <param name="item">The item a rule was searched for.</param>
    void EndRuleSearch(object rule, Mode mode, IItem item);
}
