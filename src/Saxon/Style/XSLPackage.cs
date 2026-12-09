// Ported from net/sf/saxon/style/XSLPackage.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Style;

/// <summary>
/// The outermost element of the principal stylesheet module: <c>xsl:package</c>, or
/// <c>xsl:stylesheet</c> or <c>xsl:transform</c> making an implicit package. (Java
/// <c>XSLPackage</c>.)
/// </summary>
/// <remarks>Packages aren't ported yet, so <c>package-version</c> is kept as written and a
/// package's <c>xsl:use-package</c> and <c>xsl:expose</c> children are reported as not yet
/// supported.</remarks>
public class XSLPackage : XSLModuleRoot
{
    private string? _nameAtt;
    private bool _declaredModes = true;
    private bool _prepared;

    /// <inheritdoc/>
    public override void Initialize(INodeName elemName, ISchemaType elementType, IAttributeMap atts, INodeInfo parent,
        int sequenceNumber)
    {
        base.Initialize(elemName, elementType, atts, parent, sequenceNumber);
        ProcessDefaultCollationAttribute();
        _declaredModes = LocalPart == "package";
    }

    /// <summary>The package's name (the <c>name</c> attribute of <c>xsl:package</c>), or null.</summary>
    public string? PackageName
    {
        get
        {
            if (_nameAtt is null)
            {
                PrepareAttributes();
            }
            return _nameAtt;
        }
    }

    /// <summary>The package's <c>package-version</c>, as written; "1" if absent.</summary>
    public string PackageVersion { get; private set; } = "1";

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        if (_prepared)
        {
            return;
        }
        _prepared = true;
        string? inputTypeAnnotationsAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var lexicalName = attName.DisplayName;
            var value = att.Value;
            if (lexicalName == "name" && LocalPart == "package")
            {
                _nameAtt = Whitespace.Trim(value);
            }
            else if (lexicalName == "id")
            {
                // ignored
            }
            else if (lexicalName == "version")
            {
                if (Version == -1)
                {
                    ProcessVersionAttribute(NamespaceUri.Null);
                }
            }
            else if (lexicalName == "package-version" && LocalPart == "package")
            {
                PackageVersion = Whitespace.Trim(value);
            }
            else if (lexicalName == "declared-modes" && LocalPart == "package")
            {
                _declaredModes = ProcessBooleanAttribute("declared-modes", value);
            }
            else if (lexicalName == "fixed-namespaces")
            {
                RequireXslt40Attribute("fixed-namespaces");
            }
            else if (lexicalName == "input-type-annotations")
            {
                inputTypeAnnotationsAtt = value;
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (Version == -1)
        {
            Version = 30;
            ReportAbsence("version");
        }
        if (inputTypeAnnotationsAtt is not null && inputTypeAnnotationsAtt is not ("strip" or "preserve" or "unspecified"))
        {
            CompileError("Invalid value for input-type-annotations attribute. " +
                         "Permitted values are (strip, preserve, unspecified)", "XTSE0020");
        }
    }

    /// <summary>Whether modes must be declared.</summary>
    public override bool IsDeclaredModes
    {
        get
        {
            if (_nameAtt is null)
            {
                PrepareAttributes();
            }
            return _declaredModes;
        }
    }

    /// <summary>Checks the package's children, and that its default mode is declared if it must be.</summary>
    public override void Validate(ComponentDeclaration? decl)
    {
        foreach (var child in Children())
        {
            if (child.NodeKind == SaxonType.Text || child is StyleElement { IsDeclaration: true } || child is DataElement)
            {
                continue;
            }
            if (child is StyleElement se)
            {
                if (!se.IsInXsltNamespace)
                {
                    // not in the XSLT namespace: ignored
                }
                else if (child is AbsentExtensionElement)
                {
                    // reported when the element is validated
                }
                else
                {
                    se.CompileError("Element " + child.DisplayName + " must not appear directly within " + DisplayName, "XTSE0010");
                }
            }
        }
        if (_declaredModes)
        {
            var defaultMode = GetAttributeValue("default-mode");
            if (defaultMode is not null && PrincipalStylesheetModule.RuleManager.ObtainMode(GetDefaultMode(), false) is null)
            {
                CompileError("The default mode " + defaultMode + " has not been declared in an xsl:mode declaration", "XTSE3085");
            }
        }
    }
}
