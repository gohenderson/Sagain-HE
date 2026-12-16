// Ported from net/sf/saxon/style/XSLApplyTemplates.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:apply-templates</c> instruction.</summary>
internal class XSLApplyTemplates : StyleElement
{
    private Expression? _select;
    private Expression? _separator;
    private StructuredQName? _modeName;
    private bool _useCurrentMode;
    private bool _defaultedSelectExpression = true;
    private bool _useTailRecursion;
    private Mode? _mode;
    private string? _modeAttribute;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "mode":
                    _modeAttribute = Whitespace.Trim(value);
                    break;
                case "select":
                    _select = MakeExpression(value, att);
                    _defaultedSelectExpression = false;
                    break;
                case "separator":
                    if (RequireXslt40Attribute("separator"))
                    {
                        _separator = MakeAttributeValueTemplate(value, att);
                    }
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (_modeAttribute is not null)
        {
            switch (_modeAttribute)
            {
                case "#current":
                    _useCurrentMode = true;
                    break;
                case "#unnamed":
                    _modeName = Mode.UnnamedModeName;
                    break;
                case "#default":
                    break;
                default:
                    _modeName = MakeQName(_modeAttribute, null, "mode");
                    break;
            }
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (_useCurrentMode)
        {
            using var ancestors = IterateAncestorAxis(NamedXNodeType.Make(SaxonType.Element, StandardNames.XslTemplate, Configuration));
            if (ancestors.Next() is null)
            {
                IssueWarning("Specifying mode=\"#current\" when not inside an xsl:template serves no useful purpose",
                    SaxonErrorCode.SXWN9023);
            }
        }
        else
        {
            var psm = PrincipalStylesheetModule;
            if (_modeName is null)
            {
                _modeName = GetDefaultMode();
                if (_modeName.Equals(Mode.UnnamedModeName) &&
                    psm.IsDeclaredModes && !psm.RuleManager.IsUnnamedModeExplicit)
                {
                    CompileError("The unnamed mode must be explicitly declared in an xsl:mode declaration", "XTSE3085");
                }
            }
            else if (_modeName.Equals(Mode.UnnamedModeName) && psm.IsDeclaredModes && !psm.RuleManager.IsUnnamedModeExplicit)
            {
                CompileError("The #unnamed mode must be explicitly declared in an xsl:mode declaration", "XTSE3085");
            }
            var sName = new SymbolicName(StandardNames.XslMode, _modeName);
            var containingPackage = decl!.SourceElement.ContainingPackage!;
            if (containingPackage.ComponentIndex.TryGetValue(sName, out var existing))
            {
                _mode = (Mode)existing.Actor;
            }
            if (_mode is null)
            {
                if (psm.IsDeclaredModes)
                {
                    CompileError("Mode name " + _modeName.DisplayName + " must be explicitly declared in an xsl:mode declaration", "XTSE3085");
                }
                _mode = psm.RuleManager.ObtainMode(_modeName, true);
            }
        }
        foreach (var child in Children())
        {
            if (child.NodeKind == SaxonType.Text)
            {
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    CompileError("No character data is allowed within xsl:apply-templates", "XTSE0010");
                }
            }
            else if (child is not (XSLSort or XSLWithParam))
            {
                CompileError("Invalid element " + Err.Wrap(child.DisplayName, Err.Element) +
                             " within xsl:apply-templates", "XTSE0010");
            }
        }
        if (_select is null)
        {
            Expression here = new ContextItemExpression();
            here = new ItemChecker(here, AnyXNodeType.Instance,
                () => new RoleDiagnostic(RoleDiagnostic.ContextItem, "", 0, "XTTE0510"));
            _select = new SimpleStepExpression(here, new AxisExpression(AxisInfo.Child, AnyXNodeType.Instance));
            _select.SetLocation(AllocateLocation());
            _select.SetRetainedStaticContext(MakeRetainedStaticContext());
        }
        _select = TypeCheck("select", _select);
        if (_separator is not null)
        {
            _separator = TypeCheck("separator", _separator);
        }
    }

    /// <inheritdoc/>
    protected internal override bool MarkTailCalls()
    {
        _useTailRecursion = true;
        return true;
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        var sortKeys = MakeSortKeys(compilation, decl);
        if (sortKeys is not null)
        {
            _useTailRecursion = false;
        }
        var sortedSequence = _select!;
        if (sortKeys is not null)
        {
            sortedSequence = new SortExpression(_select!, sortKeys);
        }
        CompileSequenceConstructor(compilation, decl, true);
        var rm = compilation.PrincipalStylesheetModule!.RuleManager;
        var app = new ApplyTemplates(
            sortedSequence,
            _useCurrentMode,
            _useTailRecursion,
            _defaultedSelectExpression,
            IsWithinDeclaredStreamableConstruct(),
            _mode,
            rm);
        app.SetLocation(SaveLocation());
        app.ActualParams = GetWithParamInstructions(app, compilation, decl, false);
        app.TunnelParams = GetWithParamInstructions(app, compilation, decl, true);
        if (_separator is not null)
        {
            app.SeparatorExpression = _separator;
        }
        return app;
    }
}
