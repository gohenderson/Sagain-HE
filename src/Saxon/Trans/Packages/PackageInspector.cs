// Ported from net/sf/saxon/trans/packages/PackageInspector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using System.Xml;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Resource;

namespace Sagain.Trans.Packages;

/// <summary>
/// Reads the name and version of a package from its file, without compiling it, by reading
/// the attributes of the outermost element.
/// </summary>
/// <remarks>
/// The Java sends the file through a receiver that stops at the first element; the port reads
/// the first element with an <see cref="XmlReader"/>, which does the same.
/// </remarks>
internal sealed class PackageInspector
{
    private bool _isSefFile;
    private string? _packageName;
    private string _packageVersion = "1";

    /// <summary>Why no details could be found, or null.</summary>
    public string? Diagnostics { get; private set; }

    private VersionedPackageName? NameAndVersion
    {
        get
        {
            if (_packageName is null)
            {
                return null;
            }
            try
            {
                return new VersionedPackageName(_packageName, _packageVersion);
            }
            catch (XPathException)
            {
                return null;
            }
        }
    }

    /// <summary>Reads a package's name and version from its file.</summary>
    /// <param name="top">The file.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>The package's details, or null if the file gives no name.</returns>
    /// <exception cref="XPathException">The file can't be read, or is an export from Saxon 9.</exception>
    public PackageDetails? GetPackageDetails(FileInfo top, Configuration config)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        _ = config;
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        try
        {
            JavaCharsets.RegisterCodePages();
            using var reader = XmlReader.Create(top.FullName, settings);
            if (reader.MoveToContent() == XmlNodeType.Element)
            {
                StartElement(reader);
            }
        }
        catch (Exception e) when (e is XmlException or IOException or UnauthorizedAccessException)
        {
            throw new XPathException("Cannot read package " + top.FullName + ": " + e.Message, e);
        }
        var vp = NameAndVersion;
        if (vp is null)
        {
            return null;
        }
        var uri = new Uri(top.FullName).AbsoluteUri;
        var details = new PackageDetails(vp);
        if (_isSefFile)
        {
            details.ExportLocation = new StreamSource { SystemId = uri };
        }
        else
        {
            details.SourceLocation = new StreamSource { SystemId = uri };
        }
        return details;
    }

    private void StartElement(XmlReader reader)
    {
        _isSefFile = reader.NamespaceURI == NamespaceUri.SaxonXsltExport.ToString();
        var name = reader.GetAttribute("name");
        if (name is null)
        {
            Diagnostics = "Top level element Q{" + reader.NamespaceURI + "}" + reader.LocalName + " has no @name attribute";
        }
        else
        {
            _packageName = name;
        }
        _packageVersion = reader.GetAttribute("package-version") ?? _packageVersion;
        _packageVersion = reader.GetAttribute("packageVersion") ?? _packageVersion;
        var saxonVersion = reader.GetAttribute("saxonVersion");
        if (saxonVersion is not null && saxonVersion.StartsWith("9", StringComparison.Ordinal))
        {
            throw new XPathException("Saxon " + SaxonVersion.ProductVersion + " cannot load a SEF file created using version " + saxonVersion);
        }
    }
}
