// Ported from net/sf/saxon/expr/PackageData.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Instruct;

namespace Sagain.Expr;

/// <summary>
/// What is known about the package (stylesheet package, query module or XPath expression) an
/// expression belongs to: its host language and version, whether it is schema-aware, and its
/// global variables.
/// </summary>
/// <remarks>
/// Not ported: imported schemas (<c>setImportedSchema</c>, <c>getImportedSchema</c>,
/// <c>getImportedSchemata</c>) and licensing (<c>setLocalLicenseId</c>,
/// <c>getLocalLicenseId</c>), which are Saxon-EE's; relocatable packages (<c>isRelocatable</c>,
/// <c>setRelocatable</c>), which matter only for exported SEF files; and type aliases
/// (<c>setTypeAliasManager</c>, <c>obtainTypeAliasManager</c>: XPath 4.0).
/// </remarks>
internal class PackageData
{
    /// <summary>
    /// Package data for a configuration: XPath 3.1 by default (4.0 if the configuration allows
    /// syntax extensions), with a new global slot manager.
    /// </summary>
    /// <param name="config">The configuration.</param>
    public PackageData(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        GlobalSlotManager = new SlotManager();
        HostLanguageVersion = config.AllowSyntaxExtensions ? 40 : 31;
        HostLanguage = HostLanguage.XPATH;
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; set; }

    /// <summary>The host language.</summary>
    public HostLanguage HostLanguage { get; private set; }

    /// <summary>The host language's version, times ten (for example 31 for XPath 3.1).</summary>
    public int HostLanguageVersion { get; private set; }

    /// <summary>Whether the host language is XSLT.</summary>
    public bool IsXslt => HostLanguage == HostLanguage.XSLT;

    /// <summary>Sets the host language and its version.</summary>
    /// <param name="hostLanguage">The language.</param>
    /// <param name="version">Its version, times ten.</param>
    public void SetHostLanguage(HostLanguage hostLanguage, int version)
    {
        HostLanguage = hostLanguage;
        HostLanguageVersion = version;
    }

    private Trans.KeyManager? _keyManager;

    /// <summary>
    /// The keys available to the package, used for <c>key()</c> calls and for the key behind
    /// <c>fn:idref()</c>. Made when first asked for.
    /// </summary>
    public Trans.KeyManager KeyManager
    {
        get => _keyManager ??= new Trans.KeyManager(Configuration, this);
        set => _keyManager = value;
    }

    /// <summary>The Saxon edition the package is compiled for: the configuration's own ("HE") by default.</summary>
    public string TargetEdition { get; set; } = SaxonVersion.SoftwareEdition;

    /// <summary>Whether the package is schema-aware (never, in Saxon-HE).</summary>
    public bool IsSchemaAware { get; set; }

    private Trans.DecimalFormatManager? _decimalFormatManager;

    /// <summary>The decimal formats, made with the host language's defaults when first asked for.</summary>
    public Trans.DecimalFormatManager DecimalFormatManager
    {
        get => _decimalFormatManager ??= new Trans.DecimalFormatManager(HostLanguage, HostLanguageVersion);
        set => _decimalFormatManager = value;
    }

    /// <summary>The decimal formats if any have been made or set, otherwise null.</summary>
    internal Trans.DecimalFormatManager? DecimalFormatManagerOrNull => _decimalFormatManager;

    /// <summary>The registry of the package's accumulators, or null (XSLT only).</summary>
    public Accum.AccumulatorRegistry? AccumulatorRegistry { get; set; }

    /// <summary>The slot manager for global variables, or null.</summary>
    public SlotManager? GlobalSlotManager { get; set; }

    private readonly List<GlobalVariable> _globalVariables = [];

    /// <summary>Adds a global variable to the package.</summary>
    /// <param name="variable">The variable.</param>
    public virtual void AddGlobalVariable(GlobalVariable variable) =>
        _globalVariables.Add(variable ?? throw new ArgumentNullException(nameof(variable)));

    /// <summary>The package's global variables.</summary>
    public IReadOnlyList<GlobalVariable> GlobalVariableList => _globalVariables;
}
