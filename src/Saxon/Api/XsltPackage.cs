// Ported from net/sf/saxon/s9api/XsltPackage.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon;
using Saxon.Style;
using Saxon.Trans;

namespace Sagain.Api;

/// <summary>
/// A compiled library package, which other packages can use, or which can be linked into an
/// executable. (Java <c>XsltPackage</c>.)
/// </summary>
/// <remarks>Saxon-HE can't export packages (<c>save</c>), and has no schemas.</remarks>
public class XsltPackage
{
    private readonly XsltCompiler _compiler;

    internal XsltPackage(XsltCompiler compiler, StylesheetPackage pp)
    {
        _compiler = compiler;
        UnderlyingPreparedPackage = pp;
    }

    /// <summary>The processor.</summary>
    public Processor Processor => _compiler.Processor;

    /// <summary>The package's name, or null (Java <c>getName</c>).</summary>
    public string? PackageName => UnderlyingPreparedPackage.PackageName;

    /// <summary>The package's version, as a string.</summary>
    public string Version => UnderlyingPreparedPackage.PackageVersion.ToString();

    /// <summary>The package's version.</summary>
    internal PackageVersion PackageVersion => UnderlyingPreparedPackage.PackageVersion;

    /// <summary>The whitespace stripping the package applies.</summary>
    public WhitespacePolicy WhitespaceStrippingPolicy => new(UnderlyingPreparedPackage);

    /// <summary>Links the package into an executable stylesheet.</summary>
    /// <exception cref="SaxonApiException">The package has abstract components, or can't be linked.</exception>
    public XsltExecutable Link()
    {
        try
        {
            var config = Processor.Implementation;
            var info = _compiler.UnderlyingCompilerInfo;
            var compilation = new Compilation(config, info);
            compilation.SetPackageData(UnderlyingPreparedPackage);
            UnderlyingPreparedPackage.CheckForAbstractComponents();
            var pss = new PreparedStylesheet(compilation);
            UnderlyingPreparedPackage.UpdatePreparedStylesheet(pss);
            pss.AddPackage(UnderlyingPreparedPackage);
            return new XsltExecutable(Processor, pss, info.XsltVersion);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>The compiled package.</summary>
    internal StylesheetPackage UnderlyingPreparedPackage { get; }

    /// <summary>The compiled package: <see cref="UnderlyingPreparedPackage"/>.</summary>
#pragma warning disable IDE1006, CA1024 // Named as in SaxonCS
    internal StylesheetPackage getUnderlyingPreparedPackage() => UnderlyingPreparedPackage;
#pragma warning restore IDE1006, CA1024

    /// <summary>
    /// Saves the compiled package, to be loaded later. Exporting needs Saxon-EE, so this throws
    /// <see cref="NotSupportedException"/>, as the command line's <c>-export</c> does.
    /// </summary>
    /// <param name="stream">Where the package would go.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
#pragma warning disable CA1822 // An instance member, as in SaxonCS
    public void Save(Stream stream)
#pragma warning restore CA1822
    {
        _ = stream ?? throw new ArgumentNullException(nameof(stream));
        throw new NotSupportedException("Exporting a compiled package is not available in this port");
    }
}
