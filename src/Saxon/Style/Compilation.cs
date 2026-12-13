// Ported from net/sf/saxon/style/Compilation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Trans.Packages;
using Saxon.Tree.Linked;
using Saxon.Value;

namespace Saxon.Style;

/// <summary>
/// The state of one compilation of a stylesheet: its options, the errors found so far, static
/// variables, and the modules being loaded. (Java <c>Compilation</c>.)
/// </summary>
/// <remarks>
/// Packages aren't ported yet: a compilation compiles one package, the stylesheet itself, and
/// <c>xsl:use-package</c> isn't recognized. Timing (the Java's <c>TIMING</c> flag) isn't ported.
/// </remarks>
public class Compilation
{
    private readonly List<UsePack> _packageDependencies = [];


    // (Records need IsExternalInit, which .NET Framework 4.8 lacks; a module is a value tuple.)
    private sealed class ValueAndPrecedence(IGroundedValue value, NestedIntegerValue precedence, bool isParam)
    {
        public IGroundedValue Value { get; } = value;

        public NestedIntegerValue Precedence { get; } = precedence;

        public bool IsParam { get; } = isParam;
    }

    private readonly Dictionary<StructuredQName, ValueAndPrecedence> _staticVariables = [];
    private readonly List<(DocumentKey? Key, NestedIntegerValue Precedence)> _importStack = [];
    private readonly HashSet<(DocumentKey? Key, NestedIntegerValue Precedence)> _loadedModules = [];
    private PackageData? _packageData;
    private bool _schemaAware;

    /// <summary>A compilation with a configuration and options.</summary>
    public Compilation(Configuration config, CompilerInfo info)
    {
        Configuration = config;
        CompilerInfo = info;
        _schemaAware = info.IsSchemaAware;
        IsPreScan = CompilerInfo.IsJustInTimeCompilation;
        Parameters = info.Parameters;
        AllKnownModeNames.Add(Mode.UnnamedModeName);
        QNameParser = new QNameParser(NamespaceMap.Empty)
            .WithAcceptEQName(true, info.XsltVersion)
            .WithErrorOnBadSyntax("XTSE0020")
            .WithErrorOnUnresolvedPrefix("XTSE0280");
    }

    /// <summary>Compiles a stylesheet that is a package of its own. (Java <c>compileSingletonPackage</c>.)</summary>
    /// <exception cref="XPathException">The stylesheet has static errors (they have been reported).</exception>
    public static PreparedStylesheet CompileSingletonPackage(Configuration config, CompilerInfo compilerInfo, Source source)
    {
        try
        {
            var compilation = new Compilation(config, compilerInfo);
            return StylesheetModule.LoadStylesheet(source, compilation);
        }
        catch (XPathException err)
        {
            if (!err.HasBeenReported)
            {
                compilerInfo.ErrorReporter.Report(new XmlProcessingException(err));
            }
            throw;
        }
    }

    /// <summary>Sets the package data used before the package itself exists.</summary>
    public void SetPackageData(PackageData pack) => _packageData = pack;

    /// <summary>Makes package data for the time before the package exists, if there is none.</summary>
    public void SetMinimalPackageData()
    {
        if (PackageData is null)
        {
            var pd = new PackageData(Configuration);
            pd.SetHostLanguage(HostLanguage.XSLT, CompilerInfo.XsltVersion);
            pd.IsSchemaAware = _schemaAware;
            _packageData = pd;
        }
    }

    /// <summary>
    /// Compiles the package whose top-level module is read from a source, and returns its
    /// principal module.
    /// </summary>
    /// <param name="source">The package's source.</param>
    /// <exception cref="XPathException">A static error that stops the compilation.</exception>
    public PrincipalStylesheetModule CompilePackage(Source source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        SetMinimalPackageData();
        // A source that is an already-built xsl:package tree is compiled as it is.
        var root = (source as NodeSource)?.Node;
        var outermost = root?.NodeKind switch
        {
            Type.SaxonType.Document => (INodeInfo?)root.IterateChildAxis(Type.GNode.NodeKindType.Element).Next(),
            Type.SaxonType.Element => root,
            _ => null,
        };
        if (outermost is XSLPackage)
        {
            return CompilePackage(root!);
        }
        var document = StylesheetModule.LoadStylesheetModule(source, true, this, NestedIntegerValue.Two)
            ?? throw new XPathException("No stylesheet element found at " + source.SystemId, "XPST0010");
        return CompilePackage(document);
    }

    /// <summary>
    /// Compiles the package whose top-level module is a node or document (from
    /// <c>xsl:package</c>, <c>xsl:stylesheet</c>, <c>xsl:transform</c>, or a simplified
    /// stylesheet), and returns its principal module.
    /// </summary>
    /// <exception cref="XPathException">A static error that stops the compilation.</exception>
    public PrincipalStylesheetModule CompilePackage(INodeInfo root)
    {
        if (root is null)
        {
            throw new ArgumentNullException(nameof(root));
        }
        SetMinimalPackageData();
        INodeInfo? outermost = null;
        if (root.NodeKind == Type.SaxonType.Document)
        {
            outermost = (INodeInfo?)root.IterateChildAxis(Type.GNode.NodeKindType.Element).Next();
        }
        else if (root.NodeKind == Type.SaxonType.Element)
        {
            outermost = root;
        }
        if (outermost is null)
        {
            throw new XPathException("No stylesheet element found at " + root.SystemId, "XPST0010");
        }
        if (outermost is LiteralResultElement lre)
        {
            var document = LiteralResultElement.MakeStylesheet(lre, true);
            outermost = (INodeInfo?)document.IterateChildAxis(Type.GNode.NodeKindType.Element).Next();
        }
        else if (CompilerInfo.XsltVersion >= 40 && outermost is StyleElement se && se.IsInstruction)
        {
            var document = LiteralResultElement.MakeStylesheet(se, true);
            outermost = (INodeInfo?)document.IterateChildAxis(Type.GNode.NodeKindType.Element).Next();
        }
        XSLPackage xslpackage;
        try
        {
            xslpackage = outermost as XSLPackage ?? throw new XPathException(
                    "Outermost element must be xsl:package, xsl:stylesheet, or xsl:transform (found "
                    + outermost!.DisplayName + ")", "XPST0010")
                .WithLocation(outermost);
        }
        catch (XPathException e)
        {
            if (!e.HasBeenReported)
            {
                CompilerInfo.ErrorReporter.Report(new XmlProcessingException(e));
            }
            throw;
        }
        var info = CompilerInfo;
        var factory = GetStyleNodeFactory(true);
        var psm = factory.NewPrincipalModule(xslpackage);
        var pack = psm.StylesheetPackage;
        pack.SetLanguageVersion(xslpackage.EffectiveVersion);
        pack.PackageVersion = xslpackage.PackageVersion;
        pack.PackageName = xslpackage.PackageName;
        pack.IsSchemaAware = info.IsSchemaAware || IsSchemaAware;
        pack.SetLanguageVersion(info.XsltVersion);
        pack.CreateFunctionLibrary();
        if (info.StubFunctionLibrary is not null)
        {
            pack.FunctionLibrary!.AddFunctionLibrary(info.StubFunctionLibrary);
        }
        PrincipalStylesheetModule = psm;
        _packageData = null;
        SatisfyPackageDependencies(xslpackage);
        try
        {
            psm.Preprocess(this);
        }
        catch (XPathException e)
        {
            info.ErrorReporter.Report(new XmlProcessingException(e));
            throw;
        }
        RunPhase(psm.Fixup);
        // Compile groups of like-named attribute sets into a single attributeSet object
        RunPhase(() => psm.CombineAttributeSets(this));
        RunPhase(() => psm.Compile(this));
        RunPhase(psm.Complete);
        psm.StylesheetPackage.CreatesSecondaryResultDocuments = CreatesSecondaryResultDocuments;
        return psm;
    }

    /// <summary>The packages that use the one being compiled, directly or not (to catch cycles).</summary>
    public IList<VersionedPackageName> UsingPackages { get; set; } = [];

    /// <summary>The name and version the package library expects the package to have, or null.</summary>
    public VersionedPackageName? ExpectedNameAndVersion { get; set; }

    /// <summary>Records a package that an <c>xsl:use-package</c> asks for.</summary>
    /// <param name="use">The request.</param>
    public void RegisterPackageDependency(UsePack use) => _packageDependencies.Add(use);

    /// <summary>
    /// Finds and compiles the packages that the package being compiled uses, so that their
    /// components can be added to it.
    /// </summary>
    /// <param name="thisPackage">The package being compiled.</param>
    /// <exception cref="XPathException">A package can't be found or compiled (XTSE3000), or
    /// there is a cycle of dependencies (XTSE3005).</exception>
    public void SatisfyPackageDependencies(XSLPackage thisPackage)
    {
        if (thisPackage is null)
        {
            throw new ArgumentNullException(nameof(thisPackage));
        }
        var library = CompilerInfo.PackageLibrary;
        library.CompilerInfo.TargetEdition = CompilerInfo.TargetEdition;
        XPathException? lastError = null;
        foreach (var use in _packageDependencies)
        {
            var details = library.FindPackage(use.PackageName, use.Ranges) ?? throw new XPathException(
                "Cannot find package " + use.PackageName + " (version " + use.Ranges + ")", "XTSE3000").WithLocation(use.Location);
            if (details.LoadedPackage is not null)
            {
                var used = details.LoadedPackage;
                var existing = new VersionedPackageName(used.PackageName!, used.PackageVersion);
                if (UsingPackages.Contains(existing))
                {
                    var buffer = new StringBuilder(1024);
                    foreach (var n in UsingPackages)
                    {
                        buffer.Append(n.PackageName);
                        buffer.Append(", ");
                    }
                    buffer.Append("and ");
                    buffer.Append(thisPackage.PackageName);
                    throw new XPathException("There is a cycle of package dependencies involving " + buffer, "XTSE3005");
                }
            }
            try
            {
                var disallowed = new List<VersionedPackageName>(UsingPackages) { details.NameAndVersion };
                library.ObtainLoadedPackage(details, disallowed);
            }
            catch (XPathException err)
            {
                err.MaybeSetErrorCode("XTSE3000");
                if (!err.HasBeenReported)
                {
                    ReportError(err);
                }
                lastError = err;
            }
        }
        if (lastError is not null)
        {
            throw lastError;
        }
    }

    private void RunPhase(Action phase)
    {
        if (ErrorCount == 0)
        {
            try
            {
                phase();
            }
            catch (XPathException e)
            {
                ReportError(e);
            }
        }
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>The compilation options.</summary>
    public CompilerInfo CompilerInfo { get; }

    /// <summary>The package being compiled; before it exists, the package data set for the time being.</summary>
    public PackageData? PackageData => _packageData ?? PrincipalStylesheetModule?.StylesheetPackage;

    /// <summary>Whether the compilation is schema-aware.</summary>
    public bool IsSchemaAware
    {
        get => _schemaAware;
        set
        {
            _schemaAware = value;
            PackageData!.IsSchemaAware = value;
        }
    }

    /// <summary>A factory for the elements of a stylesheet module.</summary>
    public StyleNodeFactory GetStyleNodeFactory(bool topLevel) => new(Configuration, this) { IsTopLevelModule = topLevel };

    /// <summary>The principal module of the package, once it exists.</summary>
    public PrincipalStylesheetModule? PrincipalStylesheetModule { get; private set; }

    /// <summary>Reports an error to the error reporter, and counts it.</summary>
    /// <exception cref="XPathException">The reporter asks for compilation to stop.</exception>
    public void ReportError(IXmlProcessingError err)
    {
        CompilerInfo.ErrorReporter?.Report(err);
        ErrorCount++;
        if (err.TerminationMessage is not null)
        {
            throw new XPathException(err.TerminationMessage) { HasBeenReported = true };
        }
    }

    /// <summary>Reports an error to the error reporter, unless it has been reported already, and counts it.</summary>
    public void ReportError(XPathException err)
    {
        err.SetHostLanguage(HostLanguage.XSLT);
        var el = CompilerInfo.ErrorReporter ?? Configuration.MakeErrorReporter();
        if (!err.HasBeenReported)
        {
            ErrorCount++;
            try
            {
                el.Report(new XmlProcessingException(err));
                err.HasBeenReported = true;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // ignore an error in reporting the error
            }
        }
        else if (ErrorCount == 0)
        {
            ErrorCount++;
        }
    }

    /// <summary>The number of errors reported.</summary>
    public int ErrorCount { get; private set; }

    /// <summary>Reports a warning.</summary>
    public void ReportWarning(XPathException err)
    {
        err.SetHostLanguage(HostLanguage.XSLT);
        var reporter = CompilerInfo.ErrorReporter ?? Configuration.MakeErrorReporter();
        reporter.Report(new XmlProcessingException(err) { IsWarning = true });
    }

    /// <summary>Reports a warning with a message, code and location.</summary>
    public void ReportWarning(string message, string errorCode, ILocation location)
    {
        var error = new XmlProcessingIncident(message, errorCode, location).AsWarning();
        error.HostLanguage = HostLanguage.XSLT;
        CompilerInfo.ErrorReporter.Report(error);
    }

    /// <summary>
    /// Declares a static variable or parameter, with the import precedence of its declaration;
    /// a declaration of higher precedence must agree with it (XTSE3450).
    /// </summary>
    /// <exception cref="XPathException">XTSE3450.</exception>
    public void DeclareStaticVariable(StructuredQName name, IGroundedValue value, NestedIntegerValue precedence, bool isParam)
    {
        if (_staticVariables.TryGetValue(name, out var vp))
        {
            if (vp.Precedence.CompareTo(precedence) < 0)
            {
                if (!ValuesAreCompatible(value, vp.Value))
                {
                    throw new XPathException("Incompatible values assigned for static variable " + name.DisplayName, "XTSE3450");
                }
                if (vp.IsParam != isParam)
                {
                    throw new XPathException("Static variable " + name.DisplayName + " cannot be redeclared as a param", "XTSE3450");
                }
            }
            else
            {
                return;
            }
        }
        _staticVariables[name] = new ValueAndPrecedence(value, precedence, isParam);
    }

    private static bool ValuesAreCompatible(IGroundedValue val0, IGroundedValue val1)
    {
        if (val0.Length != val1.Length)
        {
            return false;
        }
        if (val0.Length == 1)
        {
            var i0 = val0.Head();
            var i1 = val1.Head();
            return i0 switch
            {
                AtomicValue a0 => i1 is AtomicValue a1 && a0.IsIdentical(a1),
                INodeInfo => i1 is INodeInfo && i0.Equals(i1),
                _ => ReferenceEquals(i0, i1),
            };
        }
        for (var i = 0; i < val0.Length; i++)
        {
            if (!ValuesAreCompatible(val0.ItemAt(i)!, val1.ItemAt(i)!))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>The value of a static variable, or null if none is declared.</summary>
    public IGroundedValue? GetStaticVariable(StructuredQName name) =>
        _staticVariables.TryGetValue(name, out var vp) ? vp.Value : null;

    /// <summary>The import precedence of a static variable's declaration, or null if none is declared.</summary>
    public NestedIntegerValue? GetStaticVariablePrecedence(StructuredQName name) =>
        _staticVariables.TryGetValue(name, out var vp) ? vp.Precedence : null;

    /// <summary>The stylesheet modules loaded so far, by document key.</summary>
    public Dictionary<DocumentKey, DocumentImpl> StylesheetModules { get; } = [];

    /// <summary>Records that a module is being loaded (by <c>xsl:include</c> or <c>xsl:import</c>).</summary>
    public void PushModule(DocumentKey? key, NestedIntegerValue precedence) => _importStack.Add((key, precedence));

    /// <summary>Records that a module has been loaded.</summary>
    public void PopModule() => _importStack.RemoveAt(_importStack.Count - 1);

    /// <summary>The precedence with which a module is being loaded, if it is; otherwise null.</summary>
    public NestedIntegerValue? StackContainsModule(DocumentKey key)
    {
        for (var pos = _importStack.Count - 1; pos >= 0; pos--)
        {
            var dKey = _importStack[pos].Key;
            if (dKey is not null && dKey.Equals(key))
            {
                return _importStack[pos].Precedence;
            }
        }
        return null;
    }

    /// <summary>A parser for QNames in the stylesheet's attributes.</summary>
    public QNameParser QNameParser { get; }

    /// <summary>Whether templates and functions are only pre-scanned (just-in-time compilation): always false.</summary>
    public bool IsPreScan { get; set; }

    /// <summary>Whether the stylesheet may create secondary result documents.</summary>
    public bool CreatesSecondaryResultDocuments { get; set; }

    /// <summary>Whether this package is a library package.</summary>
    public bool IsLibraryPackage { get; set; }

    /// <summary>Sets the value of a static parameter.</summary>
    public void SetParameter(StructuredQName name, IGroundedValue seq) => Parameters.Put(name, seq);

    /// <summary>The values of static parameters.</summary>
    public GlobalParameterSet Parameters { get; private set; }

    /// <summary>Removes the values of all static parameters.</summary>
    public void ClearParameters() => Parameters = new GlobalParameterSet();

    /// <summary>Whether streamable constructs fall back to non-streaming evaluation.</summary>
    public bool IsFallbackToNonStreaming { get; set; }

    /// <summary>The names of the modes known to the compilation.</summary>
    public HashSet<StructuredQName> AllKnownModeNames { get; } = [];

    /// <summary>Records that a module was loaded with a precedence.</summary>
    public void AddLoadedModule(DocumentKey key, NestedIntegerValue precedence) => _loadedModules.Add((key, precedence));

    /// <summary>Whether a module was loaded with a precedence.</summary>
    public bool ExistsLoadedModule(DocumentKey key, NestedIntegerValue precedence) =>
        _loadedModules.Contains((key, precedence));
}
