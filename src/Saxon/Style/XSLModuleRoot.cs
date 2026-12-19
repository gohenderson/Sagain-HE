// Ported from net/sf/saxon/style/XSLModuleRoot.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>
/// The outermost element of a stylesheet module: <c>xsl:stylesheet</c>, <c>xsl:transform</c>
/// or <c>xsl:package</c>. (Java <c>XSLModuleRoot</c>.)
/// </summary>
internal abstract class XSLModuleRoot : StyleElement
{
    /// <summary><c>input-type-annotations</c> is unspecified.</summary>
    public const int AnnotationUnspecified = 0;

    /// <summary><c>input-type-annotations="strip"</c>.</summary>
    public const int AnnotationStrip = 1;

    /// <summary><c>input-type-annotations="preserve"</c>.</summary>
    public const int AnnotationPreserve = 2;

    /// <summary>The namespaces fixed by XSLT 4.0's <c>fixed-namespaces</c> attribute, or null.</summary>
    public NamespaceMap? FixedNamespaces { get; set; }

    /// <summary>This element.</summary>
    public override XSLModuleRoot ModuleRoot => this;

    /// <summary>Whether modes must be declared: true for <c>xsl:package</c>, unless it says otherwise.</summary>
    public virtual bool IsDeclaredModes => false;

    /// <summary>Processes this element's attributes and those of its descendants.</summary>
    public override void ProcessAllAttributes()
    {
        PrepareAttributes();
        foreach (var node in Children())
        {
            if (node is StyleElement se)
            {
                try
                {
                    se.ProcessAllAttributes();
                }
                catch (XPathException err)
                {
                    se.CompileError(err);
                }
            }
        }
    }

    /// <summary>Reports that a module root appears other than as the outermost element.</summary>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top) =>
        CompileError(DisplayName + " can appear only as the outermost element", "XTSE0010");

    /// <summary>The value of <c>input-type-annotations</c> (an <c>Annotation*</c> constant), or -1 if absent.</summary>
    public int InputTypeAnnotationsAttribute
    {
        get
        {
            var att = GetAttributeValue(NamespaceUri.Null, "input-type-annotations");
            if (att is null)
            {
                return -1;
            }
            switch (att)
            {
                case "strip":
                    return AnnotationStrip;
                case "preserve":
                    return AnnotationPreserve;
                case "unspecified":
                    return AnnotationUnspecified;
                default:
                    CompileError("Invalid value for input-type-annotations attribute. " +
                                 "Permitted values are (strip, preserve, unspecified)", "XTSE0020");
                    return AnnotationUnspecified;
            }
        }
    }
}
