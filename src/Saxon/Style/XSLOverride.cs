// Ported from net/sf/saxon/style/XSLOverride.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Style;

/// <summary>An <c>xsl:override</c> element, in an <c>xsl:use-package</c>.</summary>
internal class XSLOverride : StyleElement
{
    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            CheckUnknownAttribute(att.NodeName);
        }
    }

    private static bool IsOverridingDeclaration(INodeInfo node) =>
        node is XSLFunction or XSLTemplate or XSLGlobalVariable or XSLAttributeSet;

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        foreach (var curr in Children())
        {
            if (curr.NodeKind == SaxonType.Text)
            {
                CompileError("Character content is not allowed as a child of xsl:override", "XTSE0010");
            }
            else if (!IsOverridingDeclaration(curr))
            {
                ((StyleElement)curr).CompileError(
                    "Element " + curr.DisplayName + " is not allowed as a child of xsl:override", "XTSE0010");
            }
        }
    }

    /// <inheritdoc/>
    public override void PostValidate()
    {
        var parent = (XSLUsePackage)Parent!;
        var usedPackage = parent.UsedPackage;
        if (usedPackage is null)
        {
            return;
        }
        foreach (var curr in Children())
        {
            if (!IsOverridingDeclaration(curr))
            {
                continue;
            }
            var procedure = (IStylesheetComponent)curr;
            var name = procedure.SymbolicName;
            if (name is null)
            {
                if (curr is XSLTemplate decl)
                {
                    if (decl.Match is null)
                    {
                        decl.CompileError("An overriding template with no name must have a match pattern");
                    }
                    foreach (var modeName in decl.GetModeNames())
                    {
                        if (modeName.Equals(Mode.OmniModeName))
                        {
                            decl.CompileError("An overriding template rule must not specify mode=\"#all\"", "XTSE3440");
                        }
                        else if (modeName.Equals(Mode.UnnamedModeName) && decl.GetDefaultMode().Equals(Mode.UnnamedModeName))
                        {
                            decl.CompileError("An overriding template rule must not belong to the unnamed mode", "XTSE3440");
                        }
                    }
                }
                else
                {
                    ((StyleElement)curr).CompileError(
                        "An overriding component (other than a template rule) must have a name", "XTSE3440");
                    return;
                }
            }
            else
            {
                var overridden = usedPackage.GetComponent(name);
                if (overridden is null)
                {
                    ((StyleElement)curr).CompileError("There is no " + StandardNames.GetLocalName(name.ComponentKind) +
                                                      " named " + name.ShortName + " in the used package", "XTSE3058");
                    return;
                }
                var overriddenVis = overridden.Visibility;
                if (overriddenVis == Visibility.Undefined)
                {
                    overriddenVis = Visibility.Private;
                }
                if (overriddenVis is Visibility.Final or Visibility.Private)
                {
                    ((StyleElement)curr).CompileError(
                        "The " + StandardNames.GetLocalName(name.ComponentKind) + " named " + name.ShortName
                        + " in the used package cannot be overridden because its visibility is "
                        + Err.DescribeVisibility(overriddenVis), "XTSE3060");
                    return;
                }
                procedure.CheckCompatibility(overridden);
            }
        }
    }
}
