// Ported from net/sf/saxon/trans/rules/RuleManager.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Trace;

namespace Sagain.Trans.Rules;

/// <summary>
/// The modes of a stylesheet, and the template rules in them: the unnamed mode, and the named
/// modes, made when first mentioned.
/// </summary>
/// <remarks>
/// A rule manager made from a stylesheet package declares its modes in that package; one made
/// from a configuration (for tests, and XQuery's use) declares them in none. Registering a rule
/// takes the module's import precedences rather than the module.
/// Not ported: the compiler information (<c>CompilerInfo</c>) and streaming.
/// </remarks>
internal sealed class RuleManager
{
    private readonly Configuration _config;
    private readonly Dictionary<StructuredQName, Mode> _modes = new(5);
    private int _nextSequenceNumber;

    /// <summary>Creates a rule manager, with an unnamed mode.</summary>
    /// <param name="config">The configuration.</param>
    public RuleManager(Configuration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        UnnamedMode = config.MakeMode(Mode.UnnamedModeName);
        var c = UnnamedMode.MakeDeclaringComponent(Visibility.Private);
        c.SetVisibility(Visibility.Private, VisibilityProvenance.Defaulted);
    }

    /// <summary>Creates the rule manager of a stylesheet package, with an unnamed mode declared in it.</summary>
    /// <param name="pack">The package.</param>
    public RuleManager(Style.StylesheetPackage pack)
    {
        _package = pack ?? throw new ArgumentNullException(nameof(pack));
        _config = pack.Configuration;
        UnnamedMode = _config.MakeMode(Mode.UnnamedModeName);
        var c = UnnamedMode.MakeDeclaringComponent(Visibility.Private, pack);
        c.SetVisibility(Visibility.Private, VisibilityProvenance.Defaulted);
        pack.AddComponent(c);
    }

    private readonly Style.StylesheetPackage? _package;

    /// <summary>The package whose rules these are, or null.</summary>
    public Style.StylesheetPackage? StylesheetPackage => _package;

    /// <summary>Whether the unnamed mode was declared with <c>xsl:mode</c>.</summary>
    public bool IsUnnamedModeExplicit { get; set; }

    /// <summary>The named modes.</summary>
    public IEnumerable<Mode> AllNamedModes => _modes.Values;

    /// <summary>The unnamed mode.</summary>
    public SimpleMode UnnamedMode { get; }

    /// <summary>The mode with a name, made if it doesn't exist and <paramref name="createIfAbsent"/> is true.</summary>
    /// <param name="modeName">The mode's name, or null for the unnamed mode.</param>
    /// <param name="createIfAbsent">Whether to make the mode if it doesn't exist.</param>
    /// <returns>The mode, or null.</returns>
    /// <exception cref="ArgumentException">The name is <see cref="Mode.OmniModeName"/> (<c>#all</c>).</exception>
    public Mode? ObtainMode(StructuredQName? modeName, bool createIfAbsent)
    {
        if (modeName is null || modeName.Equals(Mode.UnnamedModeName))
        {
            return UnnamedMode;
        }
        if (modeName.Equals(Mode.OmniModeName))
        {
            throw new ArgumentException("#all is not a real mode");
        }
        if (!_modes.TryGetValue(modeName, out var m) && createIfAbsent)
        {
            m = _config.MakeMode(modeName);
            _modes[modeName] = m;
            var c = _package is null ? m.MakeDeclaringComponent(Visibility.Private) : m.MakeDeclaringComponent(Visibility.Private, _package);
            c.SetVisibility(Visibility.Private, VisibilityProvenance.Defaulted);
            _package?.AddComponent(c);
        }
        return m;
    }

    /// <summary>Adds a mode, replacing any with the same name.</summary>
    /// <param name="mode">The mode.</param>
    public void RegisterMode(Mode mode) => _modes[(mode ?? throw new ArgumentNullException(nameof(mode))).ModeName] = mode;

    /// <summary>The next number in declaration order, for a template rule.</summary>
    /// <returns>The sequence number.</returns>
    public int AllocateSequenceNumber() => _nextSequenceNumber++;

    /// <summary>Adds a template rule to a mode.</summary>
    /// <param name="pattern">The match pattern (one branch of it, if it's a union split into parts).</param>
    /// <param name="eh">The template rule.</param>
    /// <param name="mode">The mode.</param>
    /// <param name="precedence">The import precedence of the module that declares the rule.</param>
    /// <param name="minImportPrecedence">The lowest import precedence of the modules that module imports.</param>
    /// <param name="priority">The priority, or NaN for the pattern's default priority.</param>
    /// <param name="position">The rule's position in declaration order.</param>
    /// <param name="part">The rule's position among the parts of a union pattern.</param>
    public static void RegisterRule(MatchPattern pattern, TemplateRule eh, Mode mode, int precedence, int minImportPrecedence,
        double priority, int position, int part)
    {
        if (pattern is null)
        {
            throw new ArgumentNullException(nameof(pattern));
        }
        if (mode is null)
        {
            throw new ArgumentNullException(nameof(mode));
        }
        if (double.IsNaN(priority))
        {
            priority = pattern.DefaultPriority;
        }
        if (mode is SimpleMode sm)
        {
            sm.AddRule(pattern, eh, precedence, minImportPrecedence, priority, position, part);
        }
        else
        {
            mode.ActivePart.AddRule(pattern, eh, mode.MaxPrecedence, minImportPrecedence, priority, position, part);
        }
    }

    /// <summary>Allocates ranks to the rules of every mode.</summary>
    public void ComputeRankings()
    {
        UnnamedMode.ComputeRankings(0);
        foreach (var mode in _modes.Values)
        {
            mode.ComputeRankings(0);
        }
    }

    /// <summary>Sets every mode's properties from its <c>xsl:mode</c> declarations.</summary>
    public void CheckConsistency()
    {
        UnnamedMode.ResolveProperties(this);
        foreach (var mode in _modes.Values)
        {
            mode.ActivePart.ResolveProperties(this);
        }
    }

    /// <summary>Writes the template rules of every mode to an expression presenter.</summary>
    /// <param name="presenter">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void ExplainTemplateRules(ExpressionPresenter presenter)
    {
        UnnamedMode.Explain(presenter);
        foreach (var mode in _modes.Values)
        {
            mode.Explain(presenter);
        }
    }
}
