// Ported from net/sf/saxon/style/XSLTemplate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:template</c> declaration: a named template, a template rule, or both.</summary>
/// <remarks>
/// Not ported: just-in-time compilation of template rules (which the port never does, so a
/// template is never deferred), tail calls, strict
/// streamability checks, and the code injector used for tracing.
/// </remarks>
internal sealed class XSLTemplate : StyleElement, IStylesheetComponent
{
    private string? _matchAtt;
    private string? _modeAtt;
    private string? _nameAtt;
    private string? _priorityAtt;
    private string? _asAtt;
    private string? _visibilityAtt;
    private StructuredQName[]? _modeNames;
    private bool _prioritySpecified;
    private bool _explaining;
    private double _priority;
    private SlotManager? _stackFrameMap;
    private NamedTemplate? _compiledNamedTemplate;
    private readonly List<TemplateRule> _compiledTemplateRules = [];
    private bool _declaresRequiredType;
    private Visibility _visibility = Visibility.Private;
    private IItemType _requiredContextItemType = AnyItemType.Instance;
    private Optionality _contextItemOptionality = Optionality.Optional;
    private List<MatchPattern>? _subPatterns;

    /// <summary>The compiled named template, if the template has a name.</summary>
    public Actor? Actor => _compiledNamedTemplate;

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool MarkTailCalls()
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        var last = GetLastChildInstruction();
        return last is not null && last.MarkTailCalls();
    }

    /// <inheritdoc/>
    protected internal override bool MayContainParam() => true;

    /// <inheritdoc/>
    protected internal override bool IsWithinDeclaredStreamableConstruct()
    {
        try
        {
            foreach (var m in GetApplicableModes())
            {
                if (m.IsDeclaredStreamable)
                {
                    return true;
                }
            }
        }
        catch (XPathException)
        {
            return false;
        }
        return false;
    }

    /// <summary>Sets the required type of the context item (from <c>xsl:context-item</c>).</summary>
    /// <param name="type">The item type.</param>
    /// <param name="status">Whether the context item is required, optional or absent.</param>
    public void SetContextItemRequirements(IItemType type, Optionality status)
    {
        _requiredContextItemType = type;
        _contextItemOptionality = status;
    }

    /// <inheritdoc/>
    protected internal override bool IsPermittedChild(StyleElement child) =>
        child is XSLLocalParam || child?.Fingerprint == StandardNames.XslContextItem;

    /// <summary>The template's name, or null for a template rule with no name.</summary>
    public StructuredQName? TemplateName
    {
        get
        {
            if (ObjectName is null)
            {
                var nameAtt = GetAttributeValue(NamespaceUri.Null, "name");
                if (nameAtt is not null)
                {
                    ObjectName = MakeQName(nameAtt, null, "name");
                }
            }
            return ObjectName;
        }
    }

    /// <summary>A description of the template for diagnostics: its name, or its match and mode attributes.</summary>
    public string? DiagnosticId { get; private set; }

    /// <inheritdoc/>
    public SymbolicName? SymbolicName => TemplateName is null ? null : new SymbolicName(StandardNames.XslTemplate, TemplateName);

    /// <summary>The declared type of the context item.</summary>
    public IItemType RequiredContextItemType => _requiredContextItemType;

    /// <summary>The declared result type (<c>item()*</c> unless <c>as</c> is given).</summary>
    public SequenceType RequiredType { get; private set; } = SequenceType.AnySequence;

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The component isn't a template with the same name.</exception>
    public void CheckCompatibility(Component component)
    {
        if (component is null)
        {
            throw new ArgumentNullException(nameof(component));
        }
        var other = (NamedTemplate)component.Actor;
        if (!Equals(SymbolicName, other.SymbolicName))
        {
            throw new ArgumentException("The overridden component is a different template", nameof(component));
        }
        if (!RequiredType.Equals(other.RequiredType))
        {
            CompileError("The overriding template has a different required type from the overridden template", "XTSE3070");
            return;
        }
        if (!_requiredContextItemType.Equals(other.RequiredContextItemType) ||
            _contextItemOptionality != other.ContextItemOptionality)
        {
            CompileError("The context item requirement for the overriding template differs from that of the overridden template", "XTSE3070");
            return;
        }
        var overriddenParams = new HashSet<StructuredQName>();
        foreach (var lp0 in other.LocalParamDetails)
        {
            var lp1 = GetParam(lp0.Name);
            if (lp1 is null)
            {
                if (!lp0.IsTunnel)
                {
                    CompileError("The overridden template declares a parameter " +
                                 lp0.Name.DisplayName + " which is not declared in the overriding template", "XTSE3070");
                }
                return;
            }
            if (!lp1.RequiredType.Equals(lp0.RequiredType))
            {
                lp1.CompileError("The parameter " +
                                 lp0.Name.DisplayName + " has a different required type in the overridden template", "XTSE3070");
                return;
            }
            if (lp1.IsRequiredParam != lp0.IsRequired && !lp0.IsTunnel)
            {
                lp1.CompileError("The parameter " +
                                 lp0.Name.DisplayName + " is " +
                                 (lp1.IsRequiredParam ? "required" : "optional") +
                                 " in the overriding template, but " +
                                 (lp0.IsRequired ? "required" : "optional") +
                                 " in the overridden template", "XTSE3070");
                return;
            }
            if (lp1.IsTunnelParam != lp0.IsTunnel)
            {
                lp1.CompileError("The parameter " +
                                 lp0.Name.DisplayName + " is a " +
                                 (lp1.IsTunnelParam ? "tunnel" : "non-tunnel") +
                                 " parameter in the overriding template, but " +
                                 (lp0.IsTunnel ? "tunnel" : "non-tunnel") +
                                 " parameter in the overridden template", "XTSE3070");
                return;
            }
            overriddenParams.Add(lp0.Name);
        }
        foreach (var childNode in Children())
        {
            if (childNode is not XSLLocalParam param)
            {
                continue;
            }
            if (!overriddenParams.Contains(param.ObjectName!) && param.IsRequiredParam)
            {
                param.CompileError(
                    "An overriding template cannot introduce a required parameter that is not declared in the overridden template", "XTSE3070");
            }
        }
    }

    /// <summary>The template's parameter with a given name, or null.</summary>
    /// <param name="name">The parameter's name.</param>
    public XSLLocalParam? GetParam(StructuredQName name)
    {
        foreach (var param in Children())
        {
            if (param is XSLLocalParam p && name.Equals(p.ObjectName))
            {
                return p;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? extraAsAtt = null;
        foreach (var att in Attributes())
        {
            var name = att.NodeName;
            switch (name.DisplayName)
            {
                case "mode":
                    _modeAtt = Whitespace.Trim(att.Value);
                    break;
                case "name":
                    _nameAtt = Whitespace.Trim(att.Value);
                    break;
                case "match":
                    _matchAtt = att.Value;
                    break;
                case "priority":
                    _priorityAtt = Whitespace.Trim(att.Value);
                    break;
                case "as":
                    _asAtt = att.Value;
                    break;
                case "visibility":
                    _visibilityAtt = Whitespace.Trim(att.Value);
                    break;
                default:
                    if (name.HasUri(NamespaceUri.Saxon))
                    {
                        IsExtensionAttributeAllowed(name.DisplayName);
                        if (name.LocalPart == "as")
                        {
                            extraAsAtt = att.Value;
                        }
                        else if (name.LocalPart == "explain")
                        {
                            _explaining = IsYes(Whitespace.Trim(att.Value));
                        }
                    }
                    else
                    {
                        CheckUnknownAttribute(name);
                    }
                    break;
            }
        }
        try
        {
            if (_modeAtt is null)
            {
                if (_matchAtt is not null)
                {
                    _modeNames = [GetDefaultMode()];
                }
            }
            else if (_matchAtt is null)
            {
                CompileError("The mode attribute must be absent if the match attribute is absent", "XTSE0500");
            }
        }
        catch (XPathException err)
        {
            var e2 = err.ReplacingErrorCode("XTSE0020", "XTSE0550");
            e2.MaybeSetErrorCode("XTSE0280");
            e2.IsStaticError = true;
            CompileError(e2);
        }
        if (_nameAtt is not null)
        {
            ObjectName ??= MakeQName(_nameAtt, "XTSE0280", "name");
            if (_compiledNamedTemplate is not null)
            {
                _compiledNamedTemplate.TemplateName = ObjectName;
            }
            DiagnosticId = _nameAtt;
        }
        _prioritySpecified = _priorityAtt is not null;
        if (_prioritySpecified)
        {
            if (_matchAtt is null)
            {
                CompileError("The priority attribute must be absent if the match attribute is absent", "XTSE0500");
            }
            // The Java shows the priority field (still 0) in this message, not the attribute: see
            // SAXON-BUGS.md
            if (!BigDecimalValue.CastableAsDecimal(_priorityAtt!) ||
                !double.TryParse(_priorityAtt, NumberStyles.Float, CultureInfo.InvariantCulture, out _priority))
            {
                CompileError("Invalid numeric value for priority (" + _priorityAtt + ')', "XTSE0530");
            }
        }
        if (_matchAtt is not null && Match is null)
        {
            Match = MakePattern(_matchAtt, "match");
            if (DiagnosticId is null)
            {
                DiagnosticId = "match=\"" + _matchAtt + '"';
                if (_modeAtt is not null)
                {
                    DiagnosticId += " mode=\"" + _modeAtt + '"';
                }
            }
        }
        if (Match is null && _nameAtt is null)
        {
            CompileError("xsl:template must have a name or match attribute (or both)", "XTSE0500");
        }
        if (_asAtt is not null)
        {
            try
            {
                RequiredType = MakeSequenceType(_asAtt);
                _declaresRequiredType = true;
            }
            catch (XPathException e)
            {
                CompileErrorInAttribute(e, "as");
            }
        }
        if (extraAsAtt is not null)
        {
            CompileWarning("saxon:as is deprecated", SaxonErrorCode.SXWN9053);
            SequenceType extraResultType;
            _declaresRequiredType = true;
            try
            {
                extraResultType = MakeExtendedSequenceType(extraAsAtt);
            }
            catch (XPathException e)
            {
                CompileErrorInAttribute(e, "saxon:as");
                extraResultType = RequiredType; // error recovery
            }
            if (_asAtt is not null)
            {
                var rel = Subsumption.SequenceTypeRelationship(extraResultType, RequiredType);
                if (rel is Affinity.SameType or Affinity.SubsumedBy)
                {
                    RequiredType = extraResultType;
                }
                else
                {
                    CompileErrorInAttribute("When both are present, @saxon:as must be a subtype of @as", "SXER7TBA", "saxon:as");
                }
            }
            else
            {
                RequiredType = extraResultType;
            }
        }
        if (_visibilityAtt is not null)
        {
            _visibility = InterpretVisibilityValue(_visibilityAtt, "");
            if (_nameAtt is null)
            {
                CompileError("xsl:template/@visibility can be specified only if the template has a @name attribute", "XTSE0500");
            }
            else if (_compiledNamedTemplate is not null)
            {
                _compiledNamedTemplate.DeclaredVisibility = Visibility;
            }
        }
    }

    /// <summary>The names of the modes the template rule belongs to.</summary>
    /// <exception cref="XPathException">A mode name is invalid.</exception>
    public StructuredQName[] GetModeNames()
    {
        if (_modeNames is null)
        {
            _modeAtt ??= GetAttributeValue("mode") ?? "#default";
            var allModes = false;
            var tokens = Whitespace.Trim(_modeAtt).Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
            var names = new StructuredQName[tokens.Length];
            var count = 0;
            foreach (var s in tokens)
            {
                StructuredQName mname;
                if (s == "#default")
                {
                    mname = GetDefaultMode();
                }
                else if (s == "#unnamed")
                {
                    mname = Mode.UnnamedModeName;
                }
                else if (s == "#all")
                {
                    allModes = true;
                    mname = Mode.OmniModeName;
                }
                else
                {
                    mname = MakeQName(s, "XTSE0550", "mode");
                }
                for (var e = 0; e < count; e++)
                {
                    if (names[e].Equals(mname))
                    {
                        CompileError("In the list of modes, the value " + s + " is duplicated", "XTSE0550");
                    }
                }
                names[count++] = mname;
            }
            if (allModes && count > 1)
            {
                CompileError("mode='#all' cannot be combined with other modes", "XTSE0550");
            }
            _modeNames = names;
        }
        return _modeNames;
    }

    /// <summary>The modes the template rule belongs to.</summary>
    /// <exception cref="XPathException">A mode name is invalid.</exception>
    public ISet<Mode> GetApplicableModes()
    {
        var names = GetModeNames();
        var modes = new HashSet<Mode>();
        var mgr = PrincipalStylesheetModule.RuleManager;
        foreach (var name in names)
        {
            if (name.Equals(Mode.OmniModeName))
            {
                modes.Add(mgr.UnnamedMode);
                modes.UnionWith(mgr.AllNamedModes);
            }
            else
            {
                var mode = mgr.ObtainMode(name, false);
                if (mode is not null)
                {
                    modes.Add(mode);
                }
            }
        }
        return modes;
    }

    /// <summary>Whether the template rule has <c>mode="#all"</c>.</summary>
    /// <exception cref="XPathException">A mode name is invalid.</exception>
    public bool AppliesToAllModes()
    {
        foreach (var name in GetModeNames())
        {
            if (name.Equals(Mode.OmniModeName))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _stackFrameMap = new SlotManager();
        XSLMode? enclosingMode = null;
        if (Compilation.CompilerInfo.XsltVersion >= 40 && Parent is XSLMode xm)
        {
            enclosingMode = xm;
        }
        if (enclosingMode is null)
        {
            CheckTopLevel("XTSE0010", true);
        }
        else
        {
            if (_matchAtt is null)
            {
                CompileError("A template rule enclosed within xsl:mode must have a match attribute", "XTSE4010");
            }
            if (_modeAtt is not null)
            {
                CompileError("A template rule enclosed within xsl:mode must not have a mode attribute", "XTSE4010");
            }
            if (_nameAtt is not null)
            {
                CompileError("A template rule enclosed within xsl:mode must not have a name attribute", "XTSE4010");
            }
            _modeNames = [enclosingMode.ObjectName!];
        }
        if (Match is not null)
        {
            Match = TypeCheck("match", Match);
            if (Match!.ItemType is ErrorType)
            {
                IssueWarning("Pattern will never match anything", SaxonErrorCode.SXWN9015);
            }
            if (PrincipalStylesheetModule.IsDeclaredModes)
            {
                var manager = PrincipalStylesheetModule.RuleManager;
                foreach (var name in GetModeNames())
                {
                    if (name.Equals(Mode.UnnamedModeName) && !manager.IsUnnamedModeExplicit)
                    {
                        CompileError("The unnamed mode has not been declared in an xsl:mode declaration", "XTSE3085");
                    }
                    if (manager.ObtainMode(name, false) is null)
                    {
                        CompileError("Mode name " + name.DisplayName + " has not been declared in an xsl:mode declaration", "XTSE3085");
                    }
                }
            }
            if (_visibility == Visibility.Abstract)
            {
                CompileError("An abstract template must have no match attribute");
            }
        }
        var hasContent = false;
        foreach (var child in Children())
        {
            if (child is StyleElement &&
                !(child.Fingerprint == StandardNames.XslContextItem || child.Fingerprint == StandardNames.XslParam))
            {
                hasContent = true;
                break;
            }
        }
        if (_visibility == Visibility.Abstract && hasContent)
        {
            CompileError("A template with visibility='abstract' must have no body");
        }
        var splitGNode = false;
        if (Match is NodeTestPattern ntp && ntp.NodeTest.UType.Overlaps(UType.JNode))
        {
            var priority = Match.DefaultPriority;
            MatchPattern p1 = new NodeTestPattern(ntp.NodeTest.AsXNodeTest(Configuration));
            p1.SetPriority(priority);
            ExpressionTool.CopyLocationInfo(Match, p1);
            Match = p1;
            Match.SetPriority(priority);
            splitGNode = true;
        }
        if (Match is UnionPattern)
        {
            _subPatterns = new List<MatchPattern>(2);
            if (_prioritySpecified && !splitGNode)
            {
                _subPatterns.Add(Match);
            }
            else if (Compilation.CompilerInfo.XsltVersion >= 40 && !splitGNode)
            {
                var localSubPatterns = new List<MatchPattern>(2);
                GatherSubPatterns(Match, localSubPatterns);
                if (localSubPatterns.Count > 1)
                {
                    var prio = localSubPatterns[0].DefaultPriority;
                    for (var i = 1; i < localSubPatterns.Count; i++)
                    {
                        if (prio != localSubPatterns[i].DefaultPriority)
                        {
                            CompileWarning("The behavior of a union pattern whose branches have"
                                           + " different default priority has changed in XSLT 4.0."
                                           + " For compatibility, allocate an explicit priority,"
                                           + " or split into multiple template rules",
                                SaxonErrorCode.SXWN9052);
                            break;
                        }
                    }
                }
                _subPatterns.Add(Match);
            }
            else
            {
                GatherSubPatterns(Match, _subPatterns);
            }
        }
        else if (Match is not null)
        {
            _subPatterns = [Match];
        }
    }

    private static void GatherSubPatterns(MatchPattern match, List<MatchPattern> subPatterns)
    {
        if (match is UnionPattern up)
        {
            GatherSubPatterns(up.Lhs, subPatterns);
            GatherSubPatterns(up.Rhs, subPatterns);
        }
        else if (match is NodeTestPattern { NodeTest: CombinedNodeTest { Operator: OperatorSymbol.Union } cnt })
        {
            var nt = cnt.ComponentNodeTests;
            var nt0 = new NodeTestPattern(nt[0]);
            subPatterns.Add(nt0);
            ExpressionTool.CopyLocationInfo(match, nt0);
            var nt1 = new NodeTestPattern(nt[1]);
            ExpressionTool.CopyLocationInfo(match, nt1);
            subPatterns.Add(nt1);
        }
        else
        {
            subPatterns.Add(match);
        }
    }

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        if (TemplateName is not null)
        {
            _compiledNamedTemplate ??= new NamedTemplate(TemplateName);
            top.IndexNamedTemplate(decl);
        }
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        if (compilation.CompilerInfo.OptimizerOptions.IsSet(OptimizerOptions.TailCalls))
        {
            MarkTailCalls();
        }
        var body = CompileSequenceConstructor(compilation, decl, true);
        body.RestoreParentPointers();
        var rsc = MakeRetainedStaticContext();
        if (body.LocalRetainedStaticContext is null)
        {
            body.SetRetainedStaticContext(rsc); // bug 2608
        }
        if (TemplateName is not null)
        {
            CompileNamedTemplate(body);
        }
        if (Match is not null)
        {
            CompileTemplateRule(body);
        }
    }

    private void CompileNamedTemplate(Expression body)
    {
        var rsc = body.RetainedStaticContext;
        var nt = _compiledNamedTemplate!;
        nt.PackageData = rsc.PackageData;
        nt.Body = body;
        nt.StackFrameMap = _stackFrameMap;
        nt.SystemId = SystemId;
        nt.LineNumber = LineNumber;
        nt.ColumnNumber = ColumnNumber;
        nt.RequiredType = RequiredType;
        nt.SetContextItemRequirements(_requiredContextItemType, _contextItemOptionality);
        nt.RetainedStaticContext = rsc;
        nt.DeclaredVisibility = DeclaredVisibility;
        var overridden = GetOverriddenComponent();
        if (overridden is not null)
        {
            CheckCompatibility(overridden);
        }
        var cisi = Configuration.MakeContextItemStaticInfo(_requiredContextItemType, _contextItemOptionality);
        nt.Body = RefineTemplateBody(body, cisi);
        Compilation.CompilerInfo.CodeInjector?.Process(nt);
    }

    private Expression RefineTemplateBody(Expression body, ContextItemStaticInfo cisi)
    {
        var old = body;
        try
        {
            body = body.Simplify();
        }
        catch (XPathException e)
        {
            if (e.IsReportableStatically)
            {
                CompileError(e);
            }
            else
            {
                body = new ErrorExpression(e);
                ExpressionTool.CopyLocationInfo(old, body);
            }
        }
        var config = Configuration;
        if (_visibility != Visibility.Abstract)
        {
            try
            {
                if (!ReferenceEquals(RequiredType, SequenceType.AnySequence))
                {
                    var diagnosticId = DiagnosticId;
                    body = config.GetTypeChecker(false).StaticTypeCheck(body, RequiredType,
                        () => new RoleDiagnostic(RoleDiagnostic.TemplateResult, diagnosticId ?? "", 0, "XTTE0505"),
                        MakeExpressionVisitor());
                }
            }
            catch (XPathException err)
            {
                if (err.IsReportableStatically)
                {
                    CompileError(err);
                }
                body = new ErrorExpression(err);
                ExpressionTool.CopyLocationInfo(old, body);
            }
        }
        try
        {
            body = body.TypeCheck(MakeExpressionVisitor(), cisi);
        }
        catch (XPathException e)
        {
            CompileError(e);
        }
        return body;
    }

    /// <summary>Compiles the template rules, one for each mode and each branch of the pattern.</summary>
    /// <param name="body">The compiled body.</param>
    public void CompileTemplateRule(Expression body)
    {
        if (body is null)
        {
            throw new ArgumentNullException(nameof(body));
        }
        var config = Configuration;
        if (TemplateName is not null)
        {
            body = body.Copy(new RebindingMap());
        }
        foreach (var rule in _compiledTemplateRules)
        {
            var contextItemType = rule.MatchPattern!.ItemType;
            if (contextItemType.Equals(ErrorType.Instance))
            {
                contextItemType = AnyItemType.Instance;
            }
            var cisi = config.MakeContextItemStaticInfo(contextItemType, _contextItemOptionality);
            var refinedBody = body.Copy(new RebindingMap());
            refinedBody = RefineTemplateBody(refinedBody, cisi);
            rule.Body = refinedBody;
            if (Compilation.CompilerInfo.CodeInjector is { } injector)
            {
                injector.Process(rule);
                refinedBody = rule.Body!;
            }
            if (refinedBody is ComponentTracer tracer)
            {
                tracer.SetProperty("match", rule.MatchPattern);
            }
            SetCompiledTemplateRuleProperties(rule, refinedBody);
        }
    }

    private void SetCompiledTemplateRuleProperties(TemplateRule templateRule, Expression? body)
    {
        templateRule.Body = body;
        templateRule.StackFrameMap = _stackFrameMap;
        templateRule.SystemId = SystemId;
        templateRule.LineNumber = LineNumber;
        templateRule.ColumnNumber = ColumnNumber;
        templateRule.SetContextItemRequirements(_requiredContextItemType, _contextItemOptionality);
    }

    /// <summary>Registers the template rules with their modes.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public void Register(ComponentDeclaration declaration)
    {
        if (declaration is null)
        {
            throw new ArgumentNullException(nameof(declaration));
        }
        if (Match is null)
        {
            return;
        }
        var module = declaration.Module;
        var mgr = Compilation.PrincipalStylesheetModule!.RuleManager;
        IEnumerable<StructuredQName> modeNames = GetModeNames();
        var allModes = AppliesToAllModes();
        if (allModes)
        {
            modeNames = Compilation.AllKnownModeNames;
        }
        foreach (var modeName in new List<StructuredQName>(modeNames))
        {
            var mode = mgr.ObtainMode(modeName, true)!;
            if (allModes && mode.IsEnclosingMode)
            {
                continue;
            }
            if (!PrincipalStylesheetModule.CheckAcceptableModeForPackage(this, mode))
            {
                return;
            }
            if (mode.IsEnclosingMode && !(Parent is XSLMode xm && mode == xm.Mode))
            {
                CompileError("An xsl:template rule must not refer to a mode that contains enclosed template rules "
                             + "unless it is itself enclosed by that xsl:mode declaration", "XTSE4020");
            }
            var part = 0;
            var seq = mgr.AllocateSequenceNumber();
            foreach (var subPattern in _subPatterns!)
            {
                var subPattern2 = subPattern;
                var rule = Configuration.MakeTemplateRule();
                rule.Mode = mode;
                var typed = mode.ActivePart.GetPropertyValue("typed") as string;
                if (typed is "strict" or "lax")
                {
                    try
                    {
                        subPattern2 = subPattern.ConvertToTypedPattern(typed);
                    }
                    catch (XPathException e)
                    {
                        throw e.MaybeWithLocation(this);
                    }
                    if (subPattern2 != subPattern)
                    {
                        ExpressionTool.CopyLocationInfo(Match, subPattern2);
                        subPattern2.OriginalText = Match.ToString();
                    }
                }
                subPattern2 = (MatchPattern)subPattern2.Copy(new RebindingMap());
                rule.MatchPattern = subPattern2;
                _compiledTemplateRules.Add(rule);
                if (mode.IsDeclaredStreamable && !subPattern2.IsMotionless)
                {
                    // Streaming isn't available in HE: the Java falls back to a non-streamed template
                    // rule only if the configuration allows it
                    throw new XPathException("Template rule is declared streamable but the match pattern is not motionless",
                        "XTSE3430", this);
                }
                if (mode.DefaultResultType is not null)
                {
                    if (!_declaresRequiredType)
                    {
                        rule.RequiredType = mode.DefaultResultType;
                    }
                    else
                    {
                        var aff = Subsumption.SequenceTypeRelationship(RequiredType, mode.DefaultResultType);
                        if (aff != Affinity.SameType && aff != Affinity.SubsumedBy)
                        {
                            CompileError("Type declared in xsl:template/@as must be a subtype of the type declared in xsl:mode/@as",
                                "XTSE4040");
                        }
                    }
                }
                var prio = _prioritySpecified ? _priority : double.NaN;
                RuleManager.RegisterRule(subPattern2, rule, mode, module.Precedence, module.MinImportPrecedence, prio, seq, part++);
            }
        }
    }

    /// <summary>Allocates the stack frame slots that the match patterns need.</summary>
    public void AllocatePatternSlotNumbers()
    {
        if (Match is null)
        {
            return;
        }
        foreach (var templateRule in _compiledTemplateRules)
        {
            var match = templateRule.MatchPattern!;
            var nextFree = 0;
            if ((match.Dependencies & StaticProperty.DependsOnCurrentItem) != 0)
            {
                nextFree = 1;
            }
            var slots = match.AllocateSlots(SlotManager!, nextFree);
            if (slots == 0 && (match.Dependencies & StaticProperty.DependsOnUserFunctions) != 0)
            {
                slots = 1;
            }
            if (slots > 0)
            {
                templateRule.Mode!.ActivePart.AllocatePatternSlots(slots);
            }
        }
    }

    /// <inheritdoc/>
    public void Optimize(ComponentDeclaration declaration)
    {
        var config = Configuration;
        if (_compiledNamedTemplate is not null)
        {
            var body = _compiledNamedTemplate.Body!;
            var cisi = config.MakeContextItemStaticInfo(_requiredContextItemType, _contextItemOptionality);
            var visitor = MakeExpressionVisitor();
            body = body.TypeCheck(visitor, cisi);
            body = ExpressionTool.OptimizeComponentBody(body, Compilation, visitor, cisi, true);
            _compiledNamedTemplate.Body = body;
            AllocateLocalSlots(body);
            if (_explaining)
            {
                var err = config.Logger;
                err.LogInfo("Optimized expression tree for named template at line " +
                            LineNumber + " in " + SystemId + ':');
                body.Explain(err);
            }
            body.RestoreParentPointers();
        }
        if (Match is null)
        {
            return;
        }
        var visitor2 = MakeExpressionVisitor();
        foreach (var rule in _compiledTemplateRules)
        {
            if (rule.Mode!.ModeName.Equals(Mode.OmniModeName))
            {
                var contextItemType = GetContextItemTypeForTemplateRule(rule);
                var cisi = config.MakeContextItemStaticInfo(contextItemType, _contextItemOptionality);
                rule.MatchPattern!.ResetLocalStaticProperties();
                var m2 = (MatchPattern)rule.MatchPattern.Copy(new RebindingMap()).Optimize(visitor2, cisi);
                rule.MatchPattern = m2;
            }
        }
        try
        {
            foreach (var rule in _compiledTemplateRules)
            {
                if (rule.Mode!.ModeName.Equals(Mode.OmniModeName))
                {
                    continue;
                }
                var contextItemType = GetContextItemTypeForTemplateRule(rule);
                var cisi = config.MakeContextItemStaticInfo(contextItemType, _contextItemOptionality);
                var templateRuleBody = rule.Body!;
                visitor2.IsOptimizeForStreaming = rule.IsDeclaredStreamable;
                templateRuleBody = templateRuleBody.TypeCheck(visitor2, cisi);
                var th = config.TypeHierarchy;
                if (!SequenceType.AnySequence.IsSameType(rule.RequiredType, th))
                {
                    var diagnosticId = DiagnosticId;
                    templateRuleBody = config.GetTypeChecker(false).StaticTypeCheck(
                        templateRuleBody,
                        rule.RequiredType,
                        () => new RoleDiagnostic(RoleDiagnostic.TemplateResult, diagnosticId ?? "", 0),
                        visitor2);
                }
                templateRuleBody = ExpressionTool.OptimizeComponentBody(templateRuleBody, Compilation, visitor2, cisi, true);
                rule.Body = templateRuleBody;
                AllocateLocalSlots(templateRuleBody);
                foreach (var r in rule.Rules)
                {
                    var match = r.Pattern;
                    var info = config.MakeContextItemStaticInfo(match.ItemType, _contextItemOptionality);
                    var m2 = (MatchPattern)match.Optimize(visitor2, info);
                    if (m2 != match)
                    {
                        r.Pattern = m2;
                    }
                }
                if (_explaining)
                {
                    var err = config.Logger;
                    err.LogInfo("Optimized expression tree for template rule at line " +
                                LineNumber + " in " + SystemId + ':');
                    templateRuleBody.Explain(err);
                }
            }
        }
        catch (XPathException e)
        {
            CompileError(e.MaybeWithLocation(this));
        }
    }

    /// <summary>The static type of the context item for a template rule: from the pattern and <c>xsl:context-item</c>.</summary>
    /// <param name="rule">The template rule.</param>
    /// <exception cref="XPathException">XTTE0590, if they are inconsistent.</exception>
    public IItemType GetContextItemTypeForTemplateRule(TemplateRule rule)
    {
        if (rule is null)
        {
            throw new ArgumentNullException(nameof(rule));
        }
        var contextItemType = rule.MatchPattern!.ItemType;
        if (contextItemType.Equals(ErrorType.Instance))
        {
            contextItemType = AnyItemType.Instance;
        }
        if (!ReferenceEquals(_requiredContextItemType, AnyItemType.Instance))
        {
            var rel = Configuration.TypeHierarchy.Relationship(contextItemType, _requiredContextItemType);
            switch (rel)
            {
                case Affinity.Disjoint:
                    throw new XPathException("The declared context item type is inconsistent with the match pattern", "XTTE0590", this)
                        .AsTypeError();
                case Affinity.Subsumes:
                    contextItemType = _requiredContextItemType;
                    break;
            }
        }
        return contextItemType;
    }

    /// <inheritdoc/>
    public SlotManager? SlotManager => _stackFrameMap;

    /// <summary>The compiled named template, if the template has a name.</summary>
    public NamedTemplate? CompiledNamedTemplate => _compiledNamedTemplate;

    /// <summary>The match pattern, if the template is a template rule.</summary>
    public MatchPattern? Match { get; private set; }
}
