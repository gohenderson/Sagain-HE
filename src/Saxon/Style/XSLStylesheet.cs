// Ported from net/sf/saxon/style/XSLStylesheet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;

namespace Sagain.Style;

/// <summary>
/// An <c>xsl:stylesheet</c> or <c>xsl:transform</c> element of an included or imported
/// module (that of the principal module is an <see cref="XSLPackage"/>). (Java
/// <c>XSLStylesheet</c>.)
/// </summary>
internal class XSLStylesheet : XSLModuleRoot
{
    /// <inheritdoc/>
    public override void Initialize(INodeName elemName, ISchemaType elementType, IAttributeMap atts, INodeInfo parent,
        int sequenceNumber)
    {
        base.Initialize(elemName, elementType, atts, parent, sequenceNumber);
        ProcessDefaultCollationAttribute();
    }

    /// <inheritdoc/>
    protected internal override bool MayContainParam() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        ProcessDefaultCollationAttribute();
        ProcessDefaultMode();
        string? inputTypeAnnotationsAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            switch (f)
            {
                case "version":
                case "id":
                case "extension-element-prefixes":
                case "exclude-result-prefixes":
                    break;
                case "fixed-namespaces":
                    RequireXslt40Attribute(f);
                    break;
                case "input-type-annotations":
                    inputTypeAnnotationsAtt = att.Value;
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (Version == -1 && (Parent is null || Parent.NodeKind == SaxonType.Document))
        {
            ReportAbsence("version");
        }
        if (inputTypeAnnotationsAtt is not null && inputTypeAnnotationsAtt is not ("strip" or "preserve" or "unspecified"))
        {
            InvalidAttribute("input-type-annotations", "strip|preserve|unspecified");
        }
    }

    /// <summary>Checks that the element is outermost, and that its children are declarations.</summary>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (ValidationError is not null)
        {
            CompileError(ValidationError);
        }
        if (Parent is not null && Parent.NodeKind != SaxonType.Document)
        {
            CompileError(DisplayName + " must be the outermost element", "XTSE0010");
        }
        foreach (var curr in Children())
        {
            if (curr.NodeKind == SaxonType.Text || curr is StyleElement { IsDeclaration: true } || curr is DataElement)
            {
                continue;
            }
            if (curr is StyleElement se)
            {
                if (!se.IsInXsltNamespace && !se.NodeName!.HasUri(NamespaceUri.Null))
                {
                    // an extension element or literal result element in a namespace: ignored
                }
                else if (curr is AbsentExtensionElement && se.ForwardsCompatibleModeIsEnabled())
                {
                    // an unknown XSLT declaration in forwards-compatible mode: ignored
                }
                else if (curr is AbsentExtensionElement { IsNotPorted: true })
                {
                    // an XSLT declaration not ported yet: reported as that when it is validated
                }
                else if (se.IsInXsltNamespace)
                {
                    se.CompileError("Element " + curr.DisplayName + " must not appear directly within " + DisplayName, "XTSE0010");
                }
                else
                {
                    se.CompileError("Element " + curr.DisplayName + " must not appear directly within " + DisplayName +
                                    " because it is not in a namespace", "XTSE0130");
                }
            }
        }
    }
}
