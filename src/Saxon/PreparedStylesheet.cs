// Ported from net/sf/saxon/PreparedStylesheet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Style;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Trans.Rules;

namespace Sagain;

/// <summary>
/// A compiled stylesheet, ready to run: what a transformation needs of the stylesheet, shared
/// by every transformation that uses it.
/// </summary>
/// <remarks>
/// Not ported: the output URI resolver.
/// </remarks>
internal class PreparedStylesheet : Executable
{
    private Dictionary<string, PreparedStylesheet>? _nextStylesheetCache;
    private Dictionary<StructuredQName, NamedTemplate>? _namedTemplateTable;
    private IDictionary<SymbolicName, Component> _componentIndex = new Dictionary<SymbolicName, Component>();
    private readonly StructuredQName? _defaultInitialMode;

    /// <summary>Makes the compiled stylesheet for a compilation.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <exception cref="LicenseException">The compilation is schema-aware, which needs Saxon-EE.</exception>
    public PreparedStylesheet(Compilation compilation)
        : base((compilation ?? throw new ArgumentNullException(nameof(compilation))).Configuration)
    {
        var compilerInfo = compilation.CompilerInfo;
        HostLanguage = HostLanguage.XSLT;
        if (compilerInfo.IsSchemaAware)
        {
            Configuration.CheckLicensedFeature(Configuration.LicenseFeature.EnterpriseXslt, "schema-aware XSLT", -1);
            IsSchemaAware = true;
        }
        _defaultInitialMode = compilerInfo.DefaultInitialMode;
        DefaultInitialTemplateName = compilerInfo.DefaultInitialTemplate;
        CompileTimeParams = compilation.Parameters;
    }

    /// <summary>Makes a controller for a transformation, with the default initial mode (if any) as its initial mode.</summary>
    public XsltController NewController()
    {
        var c = new XsltController(Configuration, this);
        if (RuleManager is not null)
        {
            c.SetRuleManager(RuleManager);
        }
        if (_defaultInitialMode is not null)
        {
            try
            {
                c.SetInitialMode(_defaultInitialMode);
            }
            catch (XPathException)
            {
                // ignore the error if the default initial mode is not defined
            }
        }
        return c;
    }

    /// <summary>The values of the stylesheet parameters supplied when it was compiled.</summary>
    public GlobalParameterSet CompileTimeParams { get; }

    /// <summary>
    /// Checks that every required parameter has a value, and that no static parameter or
    /// parameter supplied at compile time is supplied again; then adds the compile-time values.
    /// </summary>
    /// <exception cref="XPathException">A parameter is missing (XTDE0050) or supplied when it can't be.</exception>
    public override void CheckSuppliedParameters(GlobalParameterSet parameters)
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        foreach (var entry in GlobalParameters)
        {
            if (entry.Value.IsRequiredParam)
            {
                var req = entry.Key;
                if (CompileTimeParams.Get(req) is null && parameters.Get(req) is null)
                {
                    throw new XPathException("No value supplied for required parameter " + req.DisplayName)
                        .WithErrorCode(HostLanguage == HostLanguage.XQUERY ? "XPDY0002" : "XTDE0050");
                }
            }
        }
        foreach (var name in parameters.Keys)
        {
            var decl = GetGlobalParameter(name);
            if (decl is not null && decl.IsStatic)
            {
                throw new XPathException("Parameter $" + name.DisplayName +
                                         " cannot be supplied dynamically because it is declared as static");
            }
            if (CompileTimeParams.ContainsKey(name))
            {
                throw new XPathException("Parameter $" + name.DisplayName +
                                         " cannot be supplied dynamically because a value was already supplied at compile time");
            }
        }
        foreach (var name in CompileTimeParams.Keys)
        {
            parameters.Put(name, CompileTimeParams.Get(name));
        }
    }

    /// <summary>The top-level package (Java <c>getTopLevelPackage</c>).</summary>
    public StylesheetPackage? TopLevelStylesheetPackage => (StylesheetPackage?)TopLevelPackage;

    /// <summary>The template rules and modes.</summary>
    public RuleManager? RuleManager { get; set; }

    /// <summary>Registers a named template.</summary>
    /// <param name="templateName">Its name.</param>
    /// <param name="template">The template.</param>
    public void PutNamedTemplate(StructuredQName templateName, NamedTemplate template) =>
        (_namedTemplateTable ??= new Dictionary<StructuredQName, NamedTemplate>(32))[templateName] = template;

    /// <summary>The named template with a name, or null.</summary>
    /// <param name="templateName">The name.</param>
    public NamedTemplate? GetNamedTemplate(StructuredQName templateName) =>
        _namedTemplateTable is not null && _namedTemplateTable.TryGetValue(templateName, out var t) ? t : null;

    /// <summary>The name of the default initial template, or null.</summary>
    public StructuredQName? DefaultInitialTemplateName { get; }

    /// <summary>Sets the index of the top-level package's components.</summary>
    /// <param name="index">The index.</param>
    public void SetComponentIndex(IDictionary<SymbolicName, Component> index) =>
        _componentIndex = index ?? throw new ArgumentNullException(nameof(index));

    /// <summary>
    /// The component with a name, or null. A function name with an arity also finds a function
    /// whose arity range includes it.
    /// </summary>
    /// <param name="name">The name.</param>
    public Component? GetComponent(SymbolicName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (_componentIndex.TryGetValue(name, out var c))
        {
            return c;
        }
        if (name is SymbolicName.F fnName)
        {
            foreach (var entry in _componentIndex)
            {
                var fn = entry.Key;
                if (fn.ComponentKind == StandardNames.XslFunction && fn.ComponentName.Equals(fnName.ComponentName))
                {
                    var uf = (UserFunction)entry.Value.Actor;
                    if (uf.Arity >= fnName.Arity && uf.MinimumArity <= fnName.Arity)
                    {
                        return entry.Value;
                    }
                }
            }
        }
        return null;
    }

    /// <summary>Whether a mode can be used as the initial mode of a transformation.</summary>
    /// <param name="component">The mode's component, or null.</param>
    public bool IsEligibleInitialMode(Component.M? component)
    {
        if (component is null)
        {
            return false;
        }
        // Public and final modes are always eligible
        if (component.Visibility is Visibility.Public or Visibility.Final)
        {
            return true;
        }
        // The unnamed mode is eligible by default
        var mode = component.Mode;
        if (mode.IsUnnamedMode)
        {
            return true;
        }
        // The default mode of the top-level package is eligible
        var top = TopLevelStylesheetPackage!;
        if (mode.ModeName.Equals(top.DefaultMode))
        {
            return true;
        }
        // Private modes are eligible if they're implicitly declared, and not empty
        return !top.IsDeclaredModes && !mode.IsEmpty &&
               (component.VisibilityProvenance == VisibilityProvenance.Defaulted || component.Visibility != Visibility.Private);
    }

    /// <summary>The serialization parameters declared in the stylesheet for the principal result.</summary>
    public SerializationProperties DeclaredSerializationProperties
    {
        get
        {
            var details = PrimarySerializationProperties;
            return new SerializationProperties(new OutputProperties(details.Properties), CharacterMapIndex);
        }
    }

    /// <summary>A stylesheet compiled earlier from the same URI (for <c>saxon:next-in-chain</c>), or null.</summary>
    /// <param name="href">The URI, perhaps relative.</param>
    /// <param name="baseUri">The base URI.</param>
    public PreparedStylesheet? GetCachedStylesheet(string href, string? baseUri)
    {
        var abs = AbsoluteKey(href, baseUri);
        return abs is not null && _nextStylesheetCache is not null && _nextStylesheetCache.TryGetValue(abs, out var result)
            ? result
            : null;
    }

    /// <summary>Caches a stylesheet compiled from a URI.</summary>
    /// <param name="href">The URI, perhaps relative.</param>
    /// <param name="baseUri">The base URI.</param>
    /// <param name="pss">The compiled stylesheet.</param>
    public void PutCachedStylesheet(string href, string? baseUri, PreparedStylesheet pss)
    {
        var abs = AbsoluteKey(href, baseUri);
        if (abs is not null)
        {
            (_nextStylesheetCache ??= new Dictionary<string, PreparedStylesheet>(4))[abs] = pss;
        }
    }

    private static string? AbsoluteKey(string href, string? baseUri)
    {
        try
        {
            return Functions.ResolveUri.MakeAbsolute(href, baseUri).ToString();
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Writes the named templates to an expression presenter.</summary>
    /// <param name="presenter">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void ExplainNamedTemplates(ExpressionPresenter presenter)
    {
        if (presenter is null)
        {
            throw new ArgumentNullException(nameof(presenter));
        }
        presenter.StartElement("namedTemplates");
        if (_namedTemplateTable is not null)
        {
            foreach (var t in _namedTemplateTable.Values)
            {
                presenter.StartElement("template");
                presenter.EmitAttribute("name", t.TemplateName!.DisplayName);
                presenter.EmitAttribute("line", t.LineNumber);
                presenter.EmitAttribute("module", t.SystemId);
                t.Body?.Export(presenter);
                presenter.EndElement();
            }
        }
        presenter.EndElement();
    }

    /// <summary>Writes the compiled stylesheet to an expression presenter, as XML, and closes it.</summary>
    /// <param name="presenter">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void Explain(ExpressionPresenter presenter)
    {
        if (presenter is null)
        {
            throw new ArgumentNullException(nameof(presenter));
        }
        presenter.StartElement("stylesheet");
        presenter.Namespace("fn", NamespaceUri.Fn);
        presenter.Namespace("xs", NamespaceUri.Schema);
        ExplainGlobalVariables(presenter);
        RuleManager?.ExplainTemplateRules(presenter);
        ExplainNamedTemplates(presenter);
        presenter.StartElement("accumulators");
        if (TopLevelPackage?.AccumulatorRegistry is { } registry)
        {
            foreach (var acc in registry.AllAccumulators)
            {
                acc.Export(presenter);
            }
        }
        presenter.EndElement();
        presenter.StartElement("functions");
        if (FunctionLibrary is not null)
        {
            foreach (var lib in FunctionLibrary.LibraryList)
            {
                if (lib is Functions.ExecutableFunctionLibrary efl)
                {
                    foreach (var func in efl.AllFunctions)
                    {
                        func.Export(presenter);
                    }
                }
            }
        }
        presenter.EndElement();
        presenter.EndElement();
        presenter.Close();
    }
}
