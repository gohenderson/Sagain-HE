// Ported from net/sf/saxon/trans/XsltController.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Om;
using Saxon.Trans.Rules;

namespace Saxon.Trans;

/// <summary>
/// The controller of an XSLT transformation: what a transformation needs beyond what the
/// <see cref="Controller"/> of a query has, such as the stylesheet's modes and the initial mode.
/// </summary>
/// <remarks>
/// In part: until the stylesheet compiler and packages are ported, the rule manager is given to
/// the controller (the Java gets it from the <c>PreparedStylesheet</c>), and the initial mode is
/// a mode of the rule manager. Not ported yet: the initial template and its parameters,
/// <c>xsl:message</c> counters and the message handler, output destinations and
/// <c>xsl:result-document</c>, attribute sets, accumulators, the principal output gatekeeper,
/// and tracing.
/// </remarks>
public class XsltController : Controller
{
    private Component.M? _initialMode;
    private RuleManager? _ruleManager;

    /// <summary>Creates a controller.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="executable">The compiled stylesheet, or null.</param>
    public XsltController(Configuration config, Executable? executable)
        : base(config, executable)
    {
    }

    /// <inheritdoc/>
    public override RuleManager? RuleManager => _ruleManager;

    /// <summary>Sets the rule manager (until the compiled stylesheet is ported, which holds it in the Java).</summary>
    /// <param name="ruleManager">The rule manager.</param>
    public void SetRuleManager(RuleManager ruleManager) => _ruleManager = ruleManager;

    /// <summary>Sets the initial mode.</summary>
    /// <param name="expandedModeName">The mode's name, or null for the unnamed mode.</param>
    /// <exception cref="XPathException">XTDE0045, if there's no such mode.</exception>
    public void SetInitialMode(StructuredQName? expandedModeName)
    {
        var rm = _ruleManager ?? throw new InvalidOperationException("No rule manager");
        if (expandedModeName is null || expandedModeName.Equals(Mode.UnnamedModeName))
        {
            _initialMode = rm.ObtainMode(Mode.UnnamedModeName, true)!.DeclaringComponent;
            return;
        }
        var mode = rm.ObtainMode(expandedModeName, false)
            ?? throw new XPathException("Requested initial mode " + expandedModeName + " is not defined in the stylesheet", "XTDE0045");
        _initialMode = mode.DeclaringComponent;
    }

    /// <summary>The name of the initial mode, or null if none has been set.</summary>
    public StructuredQName? InitialModeName => _initialMode?.Mode.ModeName;

    /// <summary>The initial mode: the unnamed mode if none has been set.</summary>
    public Mode InitialMode => (_initialMode ??= (_ruleManager ?? throw new InvalidOperationException("No rule manager"))
        .UnnamedMode.DeclaringComponent!).Mode;

    /// <summary>
    /// Applies templates in the initial mode to a sequence of items, writing the result to an
    /// outputter (the core of a transformation's <c>applyTemplates</c>).
    /// </summary>
    /// <param name="selection">The items to apply templates to.</param>
    /// <param name="output">The destination.</param>
    /// <param name="parameters">The parameters, or null.</param>
    /// <param name="tunnelParameters">The tunnel parameters, or null.</param>
    public void ApplyTemplates(ISequence selection, Event.IOutputter output, ParameterSet? parameters = null,
        ParameterSet? tunnelParameters = null)
    {
        if (selection is null)
        {
            throw new ArgumentNullException(nameof(selection));
        }
        var mode = InitialMode;
        var context = NewXPathContext();
        context.TrackFocus(selection.Iterate());
        context.SetCurrentMode(mode.DeclaringComponent);
        context.SetCurrentComponent(mode.DeclaringComponent);
        mode.ApplyTemplates(parameters, tunnelParameters, null, output, context, Expr.Parser.Loc.None);
    }
}
