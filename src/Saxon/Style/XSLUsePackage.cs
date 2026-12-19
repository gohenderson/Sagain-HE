// Ported from net/sf/saxon/style/XSLUsePackage.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// An <c>xsl:use-package</c> declaration: it brings in the components of another package,
/// with the visibilities its <c>xsl:accept</c> children give them, overridden by its
/// <c>xsl:override</c> children.
/// </summary>
internal class XSLUsePackage : StyleElement
{
    private string? _nameAtt;
    private PackageVersionRanges? _versionRanges;
    private List<XSLAccept>? _acceptors;

    private StylesheetPackage? _usedPackage;

    /// <summary>The package used, once found; or null.</summary>
    public override StylesheetPackage? UsedPackage => _usedPackage;

    /// <summary>Finds the package used, in the package library.</summary>
    /// <param name="info">The compiler options, with the package library.</param>
    internal void FindUsedPackage(CompilerInfo info)
    {
        if (_usedPackage is not null)
        {
            return;
        }
        _nameAtt ??= GetAttributeValue(NamespaceUri.Null, "name") is { } n ? Whitespace.Trim(n) : null;
        if (_nameAtt is null)
        {
            ReportAbsence("name");
            _nameAtt = "unnamed-package";
        }
        var ranges = GetPackageVersionRanges();
        var pack = ranges is null ? null : info.PackageLibrary.FindPackage(_nameAtt, ranges);
        _usedPackage = pack?.LoadedPackage;
        if (_usedPackage is null)
        {
            CompileErrorInAttribute("Package " + _nameAtt + " could not be found", "XTSE3000", "name");
            _usedPackage = new StylesheetPackage(Configuration);
        }
        var gcr = _usedPackage.ContextItemRequirements;
        if (gcr is not null && gcr.ContextValueOptionality == Optionality.Required)
        {
            CompileError("Package " + GetAttributeValue(NamespaceUri.Null, "name") +
                         " requires a global context item, so it cannot be used as a library package", "XTTE0590");
        }
    }

    private PackageVersionRanges? GetPackageVersionRanges()
    {
        if (_versionRanges is null)
        {
            PrepareAttributes();
        }
        return _versionRanges;
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        var ranges = "*";
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            if (f == "name")
            {
                _nameAtt = Whitespace.Trim(att.Value);
            }
            else if (f == "package-version")
            {
                ranges = Whitespace.Trim(att.Value)!.Replace("\\", "");
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        try
        {
            _versionRanges = new PackageVersionRanges(ranges);
        }
        catch (XPathException e)
        {
            CompileError(e);
        }
    }

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        foreach (var child in Children())
        {
            if (child.NodeKind == SaxonType.Text)
            {
                CompileError("Character content is not allowed as a child of xsl:use-package");
            }
            else if (child is not (XSLAccept or XSLOverride))
            {
                CompileError("Child element " + Err.Wrap(child.DisplayName, Err.Element) +
                             " is not allowed as a child of xsl:use-package", "XTSE0010");
            }
        }
    }

    private HashSet<SymbolicName> GetExplicitAcceptedComponentNames()
    {
        var explicitAccepts = new HashSet<SymbolicName>();
        foreach (var child in Children())
        {
            if (child is XSLAccept accept)
            {
                foreach (var test in accept.ExplicitComponentTests)
                {
                    if (test.SymbolicNameIfExplicit is { } name)
                    {
                        explicitAccepts.Add(name);
                    }
                }
            }
        }
        return explicitAccepts;
    }

    /// <inheritdoc/>
    public override void PostValidate()
    {
        foreach (var curr in Children())
        {
            if (curr is XSLOverride or XSLAccept)
            {
                ((StyleElement)curr).PostValidate();
            }
        }
        var accepts = GetExplicitAcceptedComponentNames();
        var overrides = GetNamedOverrides();
        if (accepts.Count > 0)
        {
            foreach (var o in overrides)
            {
                if (accepts.Contains(o))
                {
                    CompileError("Cannot accept and override the same component (" + o + ")", "XTSE3051");
                }
                if (o.ComponentKind == StandardNames.XslFunction)
                {
                    var n = new SymbolicName.F(o.ComponentName, -1);
                    if (accepts.Contains(n))
                    {
                        CompileError("Cannot accept and override the same function (" + o + ")", "XTSE3051");
                    }
                }
            }
        }
    }

    /// <summary>The <c>xsl:accept</c> children.</summary>
    internal IList<XSLAccept> Acceptors
    {
        get
        {
            if (_acceptors is null)
            {
                _acceptors = new List<XSLAccept>();
                foreach (var decl in Children())
                {
                    if (decl is XSLAccept accept)
                    {
                        _acceptors.Add(accept);
                    }
                }
            }
            return _acceptors;
        }
    }

    /// <summary>
    /// Adds the overriding declarations to the package's top-level declarations, and records
    /// the names of the components they override.
    /// </summary>
    internal void GatherNamedOverrides(PrincipalStylesheetModule module, IList<ComponentDeclaration> topLevel, ISet<SymbolicName> overrides)
    {
        if (UsedPackage is null)
        {
            return; // error already reported
        }
        foreach (var childNode in Children())
        {
            if (childNode is not XSLOverride o)
            {
                continue;
            }
            foreach (var grandchild in o.Children())
            {
                if (grandchild is not IStylesheetComponent overridingDeclaration)
                {
                    continue;
                }
                var decl = new ComponentDeclaration(module, (StyleElement)overridingDeclaration);
                topLevel.Add(decl);
                var name = overridingDeclaration.SymbolicName;
                if (name is not null)
                {
                    overrides.Add(name);
                }
                else if (overridingDeclaration is XSLTemplate template &&
                         template.GetAttributeValue(NamespaceUri.Null, "match") is not null)
                {
                    foreach (var m in template.GetModeNames())
                    {
                        overrides.Add(new SymbolicName(StandardNames.XslMode, m));
                    }
                }
            }
        }
    }

    private HashSet<SymbolicName> GetNamedOverrides()
    {
        var overrides = new HashSet<SymbolicName>();
        foreach (var childNode in Children())
        {
            if (childNode is not XSLOverride o)
            {
                continue;
            }
            foreach (var grandchild in o.Children())
            {
                if (grandchild is not IStylesheetComponent overridingDeclaration)
                {
                    continue;
                }
                if (overridingDeclaration.SymbolicName is { } name)
                {
                    overrides.Add(name);
                }
            }
        }
        return overrides;
    }

    /// <summary>
    /// For the modes that overriding template rules are in, makes compound modes of the used
    /// package's rules and the overriding ones; and registers the used package's other modes.
    /// </summary>
    internal void GatherRuleOverrides(PrincipalStylesheetModule module, ISet<SymbolicName> overrides)
    {
        var thisPackage = module.StylesheetPackage;
        var ruleManager = module.RuleManager;
        var overriddenModes = new HashSet<SymbolicName>();
        foreach (var childNode in Children())
        {
            if (childNode is not XSLOverride o)
            {
                continue;
            }
            foreach (var grandchild in o.Children())
            {
                if (grandchild is not XSLTemplate overridingDeclaration)
                {
                    continue;
                }
                if (overridingDeclaration.GetAttributeValue(NamespaceUri.Null, "match") is null)
                {
                    continue;
                }
                foreach (var modeName in overridingDeclaration.GetModeNames())
                {
                    if (modeName.Equals(Mode.OmniModeName))
                    {
                        overridingDeclaration.CompileError("The mode name #all must not appear in an overriding template rule", "XTSE3440");
                        continue;
                    }
                    var symbolicName = new SymbolicName(StandardNames.XslMode, modeName);
                    overrides.Add(symbolicName);
                    overriddenModes.Add(symbolicName);
                    var derivedComponent = (Component.M?)thisPackage.GetComponent(symbolicName);
                    if (derivedComponent is null)
                    {
                        overridingDeclaration.CompileError("Mode " + modeName.DisplayName + " is not defined in the used package", "XTSE3060");
                        continue;
                    }
                    if (derivedComponent.BaseComponent is null)
                    {
                        overridingDeclaration.CompileError("Mode " + modeName.DisplayName +
                                                           " cannot be overridden because it is local to this package", "XTSE3440");
                        continue;
                    }
                    var usedComponent = (Component.M)derivedComponent.BaseComponent;
                    if (usedComponent.Visibility == Visibility.Final)
                    {
                        overridingDeclaration.CompileError("Cannot define overriding template rules in mode " + modeName.DisplayName +
                                                           " because it has visibility=final", "XTSE3060");
                        continue;
                    }
                    var usedMode = usedComponent.Mode;
                    if (usedComponent.Visibility != Visibility.Public)
                    {
                        overridingDeclaration.CompileError("Cannot override template rules in mode " + modeName.DisplayName +
                                                           ", because the mode is not public", "XTSE3060");
                        continue;
                    }
                    if (derivedComponent.Actor == usedMode)
                    {
                        var overridingMode = new SimpleMode(modeName);
                        var newCompoundMode = new CompoundMode(usedMode, overridingMode);
                        ((Expr.Instruct.Actor)newCompoundMode).DeclaringComponent = derivedComponent;
                        ruleManager.RegisterMode(newCompoundMode);
                        derivedComponent.Mode = newCompoundMode;
                    }
                }
            }
        }
        var usedPackageRuleManager = UsedPackage!.RuleManager;
        if (usedPackageRuleManager is not null)
        {
            foreach (var m in new List<Mode>(usedPackageRuleManager.AllNamedModes))
            {
                var sn = m.SymbolicName;
                if (!overriddenModes.Contains(sn))
                {
                    var c = thisPackage.GetComponent(sn);
                    if (c is not null && c.Visibility != Visibility.Private)
                    {
                        ruleManager.RegisterMode((Mode)c.Actor);
                    }
                }
            }
        }
    }
}
