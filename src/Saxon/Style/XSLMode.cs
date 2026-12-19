// Ported from net/sf/saxon/style/XSLMode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:mode</c> declaration.</summary>
internal sealed class XSLMode : StyleElement
{
    private SimpleMode? _mode;
    private bool _prepared;
    private bool _streamable;
    private bool _traceMatching;
    private SequenceType? _requiredType;
    private ISet<Expr.Accum.Accumulator>? _accumulators;

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    public override bool IsInstruction => false;

    /// <summary>The mode's name: <see cref="Trans.Mode.UnnamedModeName"/> when it has none.</summary>
    public override StructuredQName? ObjectName
    {
        get
        {
            var qn = base.ObjectName;
            if (qn is null)
            {
                var nameAtt = GetAttributeValue(NamespaceUri.Null, "name") is { } n ? Whitespace.Trim(n) : null;
                if (nameAtt is null)
                {
                    return Trans.Mode.UnnamedModeName;
                }
                qn = MakeQName(nameAtt, null, "name");
                base.ObjectName = qn;
            }
            return qn;
        }
        set => base.ObjectName = value;
    }

    /// <summary>The mode this declaration declares, once indexed.</summary>
    public SimpleMode? Mode => _mode;

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        var name = ObjectName!;
        var enclosing = HasChildNodes;
        var sName = new SymbolicName(StandardNames.XslMode, name);
        var componentIndex = top.StylesheetPackage.ComponentIndex;
        if (!name.Equals(Trans.Mode.UnnamedModeName))
        {
            componentIndex.TryGetValue(sName, out var other);
            if (other is not null && other.DeclaringPackage != top.StylesheetPackage)
            {
                CompileError("Mode " + name.DisplayName +
                             " conflicts with a public named mode in package " +
                             other.DeclaringPackage?.PackageName, "XTSE3050");
            }
            if (other is not null && (((Trans.Mode)other.Actor).IsEnclosingMode || HasChildNodes))
            {
                CompileError("The mode name " + name.DisplayName +
                             " identifies an enclosing mode so its name must be unique ", "XTSE4025");
            }
        }
        _mode = (SimpleMode)top.RuleManager.ObtainMode(name, true)!;
        _mode.IsEnclosingMode = enclosing;
        if (name.Equals(Trans.Mode.UnnamedModeName))
        {
            top.RuleManager.IsUnnamedModeExplicit = true;
        }
        else if (_mode.DeclaringComponent!.DeclaringPackage != ContainingPackage)
        {
            CompileError("Mode name conflicts with a mode in a used package", "XTSE3050");
        }
        else
        {
            top.IndexMode(decl);
            var declaredVisibility = DeclaredVisibility;
            var actualVisibility = declaredVisibility == Visibility.Undefined ? Visibility.Private : declaredVisibility;
            var provenance = declaredVisibility == Visibility.Undefined ? VisibilityProvenance.Defaulted : VisibilityProvenance.Explicit;
            _mode.DeclaringComponent.SetVisibility(actualVisibility, provenance);
            top.IndexMode(decl);
        }
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? nameAtt = null;
        string? visibilityAtt = null;
        string? asAtt = null;
        if (_prepared)
        {
            return;
        }
        _prepared = true;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            var value = att.Value;
            switch (f)
            {
                case "streamable":
                    _streamable = ProcessStreamableAtt(value);
                    break;
                case "name":
                    nameAtt = Whitespace.Trim(value)!;
                    if (nameAtt != "#default")
                    {
                        base.ObjectName = MakeQName(nameAtt, null, "name");
                    }
                    break;
                case "use-accumulators":
                    _accumulators = PrincipalStylesheetModule!.StylesheetPackage
                        .AccumulatorRegistry!.GetUsedAccumulators(value, this);
                    break;
                case "on-multiple-match":
                    switch (Whitespace.Trim(value))
                    {
                        case "fail":
                        case "use-last":
                            break;
                        default:
                            InvalidAttribute(f, "fail|use-last");
                            break;
                    }
                    break;
                case "on-no-match":
                    switch (Whitespace.Trim(value))
                    {
                        case "text-only-copy":
                        case "shallow-copy":
                        case "deep-copy":
                        case "shallow-skip":
                        case "deep-skip":
                        case "fail":
                            break;
                        case "shallow-copy-all":
                            RequireXslt40Attribute("shallow-copy-all");
                            break;
                        default:
                            InvalidAttribute(f, "text-only-copy|shallow-copy|deep-copy|shallow-skip|deep-skip|fail");
                            break;
                    }
                    break;
                case "warning-on-multiple-match":
                    ProcessBooleanAttribute("warning-on-multiple-match", value);
                    break;
                case "warning-on-no-match":
                    ProcessBooleanAttribute("warning-on-no-match", value);
                    break;
                case "typed":
                    CheckAttributeValue("typed", Whitespace.Trim(value)!, false,
                        ["0", "1", "false", "lax", "no", "strict", "true", "unspecified", "yes"]);
                    break;
                case "visibility":
                    visibilityAtt = Whitespace.Trim(value)!;
                    var visibility = InterpretVisibilityValue(visibilityAtt, "");
                    if (visibility == Visibility.Abstract)
                    {
                        InvalidAttribute(f, "public|private|final");
                    }
                    _mode!.DeclaredVisibility = visibility;
                    break;
                case "as":
                    if (RequireXslt40Attribute("as"))
                    {
                        asAtt = value;
                    }
                    break;
                case "copy-namespaces":
                    if (RequireXslt40Attribute("copy-namespaces"))
                    {
                        ProcessBooleanAttribute("copy-namespaces", value);
                    }
                    break;
                default:
                    if (attName.HasUri(NamespaceUri.Saxon))
                    {
                        IsExtensionAttributeAllowed(attName.DisplayName);
                        if (attName.LocalPart == "trace")
                        {
                            _traceMatching = ProcessBooleanAttribute("saxon:trace", value);
                        }
                        else if (attName.LocalPart == "as")
                        {
                            asAtt = value;
                        }
                    }
                    else
                    {
                        CheckUnknownAttribute(attName);
                    }
                    break;
            }
        }
        if (nameAtt is null && visibilityAtt is not null && _mode!.DeclaredVisibility != Visibility.Private)
        {
            CompileError("The unnamed mode must be private", "XTSE0020");
        }
        var manager = PrincipalStylesheetModule.RuleManager;
        if (ObjectName is null)
        {
            _mode = manager.UnnamedMode;
        }
        else
        {
            var m = manager.ObtainMode(ObjectName, true);
            if (m is SimpleMode sm)
            {
                _mode = sm;
            }
            else
            {
                CompileError("Mode name refers to an overridden mode");
                _mode = manager.UnnamedMode;
            }
        }
        _mode!.ObtainDeclaringComponent(this);
        _mode.IsModeTracing = _traceMatching; // Saxon extension; ignore the complications of multiple xsl:mode declarations for now
        if (asAtt is not null)
        {
            try
            {
                _requiredType = MakeSequenceType(asAtt);
            }
            catch (XPathException e)
            {
                CompileErrorInAttribute(e, "as");
                _requiredType = SequenceType.AnySequence;
            }
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        CheckTopLevel("XTSE0010", false);
        foreach (var att in Attributes())
        {
            var f = att.NodeName.DisplayName;
            var attValue = att.Value;
            if (f is "streamable" or "on-multiple-match" or "on-no-match" or "warning-on-multiple-match"
                    or "warning-on-no-match" or "typed" or "visibility" ||
                (f == "copy-namespaces" && Compilation.CompilerInfo.XsltVersion >= 40))
            {
                var trimmed = Whitespace.Trim(attValue);
                string? normalizedAtt;
                if (trimmed is "true" or "1")
                {
                    normalizedAtt = "yes";
                }
                else if (trimmed is "false" or "0")
                {
                    normalizedAtt = "no";
                }
                else
                {
                    normalizedAtt = trimmed;
                }
                if (f == "streamable" && !_streamable)
                {
                    normalizedAtt = "no";
                }
                _mode!.ActivePart.SetExplicitProperty(f, normalizedAtt!, decl.Precedence);
            }
            else if (f == "use-accumulators" && _accumulators is not null /* can be null after an error */)
            {
                var names = new string[_accumulators.Count];
                var i = 0;
                foreach (var acc in _accumulators)
                {
                    names[i++] = acc.AccumulatorName!.EQName;
                }
                Array.Sort(names, string.CompareOrdinal);
                _mode!.ActivePart.SetExplicitProperty(f, string.Join(" ", names), decl.Precedence);
            }
            else if (f == "as")
            {
                _mode!.SetExplicitProperty("as", _requiredType!, decl.Precedence);
            }
        }
        if (Compilation.CompilerInfo.XsltVersion != 40)
        {
            CheckEmpty();
        }
        else if (HasChildNodes)
        {
            if (GetAttributeValue(NamespaceUri.Null, "name") is null)
            {
                CompileError("A xsl:mode declaration with child xsl:template elements " +
                             "must have a name attribute", "XTSE4005");
            }
            var v = GetAttributeValue(NamespaceUri.Null, "default-mode");
            if (v is not null && !ObjectName!.Equals(MakeQName(v, null, "default-mode")))
            {
                CompileError("A xsl:mode declaration with child xsl:template elements must not have " +
                             "a default-mode attribute that differs from the mode name", "XTSE4015");
            }
            foreach (var n in Children())
            {
                if (n.NodeKind == SaxonType.Element && n is not XSLTemplate)
                {
                    CompileError("The only children permitted for xsl:mode are xsl;template elements");
                }
                v = n.GetAttributeValue(NamespaceUri.Null, "default-mode");
                if (v is not null && !ObjectName!.Equals(MakeQName(v, null, "default-mode")))
                {
                    CompileError("An xsl:template declaration within an enclosing xsl:mode must not have " +
                                 "a default-mode attribute that differs from the mode name", "XTSE4015");
                }
            }
        }
        CheckTopLevel("XTSE0010", false);
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        var pack = PrincipalStylesheetModule.StylesheetPackage;
        if (pack.GetComponent(_mode!.SymbolicName) is null)
        {
            throw new InvalidOperationException("The mode " + _mode.ModeName.DisplayName + " has no component");
        }
        foreach (var t in Children())
        {
            if (t is XSLTemplate template)
            {
                var templateDecl = new ComponentDeclaration(decl.Module, template);
                template.CompileDeclaration(compilation, templateDecl);
            }
        }
    }
}
