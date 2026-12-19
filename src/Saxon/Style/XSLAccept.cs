// Ported from net/sf/saxon/style/XSLAccept.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Om;
using Sagain.Pattern.QName;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>An <c>xsl:accept</c> element, in an <c>xsl:use-package</c>.</summary>
internal class XSLAccept : XSLAcceptExpose
{
    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (Parent is not XSLUsePackage usePackage)
        {
            CompileError("Parent of xsl:accept must be xsl:use-package");
            return;
        }
        var pack = usePackage.UsedPackage;
        if (pack is null)
        {
            return;
        }
        foreach (var test in ExplicitComponentTests)
        {
            if (test.QNameTest is SpecificQNameTest specific)
            {
                var kind = test.ComponentKind;
                if (kind == -1)
                {
                    // component="*" with a name that isn't a wildcard, already reported (XTSE3032).
                    // The Java goes on, and fails with an ArrayIndexOutOfBoundsException making the
                    // message for the component it can't find (SAXON-BUGS.md, bug 85).
                    continue;
                }
                var name = specific.StructuredQName;
                var sName = kind == StandardNames.XslFunction
                    ? new SymbolicName.F(name, test.Arity)
                    : new SymbolicName(kind, name);
                var comp = pack.GetComponent(sName);
                var found = false;
                if (comp is null)
                {
                    if (kind == StandardNames.XslFunction && test.Arity == -1)
                    {
                        for (var i = 0; i <= pack.MaxFunctionArity; i++)
                        {
                            sName = new SymbolicName.F(name, i);
                            comp = pack.GetComponent(sName);
                            if (comp is not null)
                            {
                                CheckCompatibility(sName, comp.Visibility, Visibility);
                                found = true;
                            }
                        }
                    }
                }
                else
                {
                    CheckCompatibility(sName, comp.Visibility, Visibility);
                    found = true;
                }
                if (!found)
                {
                    CompileError("No " + sName + " exists in the used package", "XTSE3030");
                }
            }
        }
    }

    /// <summary>Reports XTSE3040 if a component can't be accepted with a visibility.</summary>
    /// <param name="name">The component's name.</param>
    /// <param name="declared">Its visibility in the used package.</param>
    /// <param name="exposed">The visibility asked for.</param>
    protected void CheckCompatibility(SymbolicName name, Visibility declared, Visibility exposed)
    {
        if (!IsCompatible(declared, exposed))
        {
            CompileError("The " + name + " is declared as " + Err.DescribeVisibility(declared)
                         + " and cannot be accepted as " + Err.DescribeVisibility(exposed), "XTSE3040");
        }
    }

    /// <summary>Whether a component of a visibility can be accepted with another.</summary>
    /// <param name="declared">Its visibility in the used package.</param>
    /// <param name="exposed">The visibility asked for.</param>
    public static bool IsCompatible(Visibility declared, Visibility exposed) => declared switch
    {
        Visibility.Public => exposed is Visibility.Public or Visibility.Private or Visibility.Final or Visibility.Hidden,
        Visibility.Abstract => exposed is Visibility.Abstract or Visibility.Hidden,
        Visibility.Final => exposed is Visibility.Private or Visibility.Final or Visibility.Hidden,
        Visibility.Undefined => true,
        _ => false,
    };
}
