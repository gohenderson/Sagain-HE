// Ported from net/sf/saxon/style/XSLExpose.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Pattern.QName;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>An <c>xsl:expose</c> declaration, in an <c>xsl:package</c>.</summary>
internal class XSLExpose : XSLAcceptExpose
{
    /// <summary>Reports XTSE3025 or XTSE3010 if a component can't be exposed with a visibility.</summary>
    /// <param name="name">The component's name.</param>
    /// <param name="declared">Its declared visibility.</param>
    /// <param name="exposed">The visibility asked for.</param>
    protected void CheckCompatibility(SymbolicName name, Visibility declared, Visibility exposed)
    {
        if (exposed == Visibility.Abstract && declared != Visibility.Abstract)
        {
            CompileError("The " + name + " cannot be exposed as " + Err.DescribeVisibility(exposed)
                         + " because it is not originally declared as abstract", "XTSE3025");
        }
        if (!IsCompatible(declared, exposed))
        {
            CompileError("The " + name + " is declared as " + Err.DescribeVisibility(declared)
                         + " and cannot be exposed as " + Err.DescribeVisibility(exposed), "XTSE3010");
        }
    }

    /// <summary>Whether a component of a visibility can be exposed with another.</summary>
    /// <param name="declared">Its declared visibility.</param>
    /// <param name="exposed">The visibility asked for.</param>
    public static bool IsCompatible(Visibility declared, Visibility exposed)
    {
        if (declared == exposed || declared == Visibility.Undefined)
        {
            return true;
        }
        return declared switch
        {
            Visibility.Public => exposed is Visibility.Private or Visibility.Final or Visibility.Hidden,
            Visibility.Abstract => exposed == Visibility.Hidden,
            Visibility.Final => exposed is Visibility.Private or Visibility.Hidden,
            _ => false,
        };
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        var psm = PrincipalStylesheetModule!;
        var exposedVisibility = Visibility;
        foreach (var test in ExplicitComponentTests)
        {
            if (test.QNameTest is not SpecificQNameTest specific)
            {
                continue;
            }
            var qName = specific.StructuredQName;
            var kind = test.ComponentKind;
            if (kind == -1)
            {
                // component="*" with a name that isn't a wildcard, already reported (XTSE3022).
                // The Java goes on, and fails with an ArrayIndexOutOfBoundsException making the
                // message for the component it can't find (SAXON-BUGS.md, bug 85).
                continue;
            }
            var sName = kind == StandardNames.XslFunction
                ? new SymbolicName.F(qName, test.Arity)
                : new SymbolicName(kind, qName);
            var found = false;
            switch (kind)
            {
                case StandardNames.XslTemplate:
                    {
                        var template = psm.GetNamedTemplate(qName);
                        found = template is not null;
                        if (found)
                        {
                            CheckCompatibility(template!.SymbolicName, template.DeclaredVisibility, exposedVisibility);
                        }
                        break;
                    }
                case StandardNames.XslVariable:
                    {
                        var binding = psm.GetGlobalVariableBinding(qName);
                        if (binding is not null && binding.SourceElement is not XSLGlobalParam)
                        {
                            found = true;
                            var v = ((XSLGlobalVariable)binding.SourceElement).CompiledVariable!;
                            CheckCompatibility(v.SymbolicName, v.DeclaredVisibility, Visibility);
                        }
                        break;
                    }
                case StandardNames.XslAttributeSet:
                    {
                        var declarations = psm.GetAttributeSetDeclarations(qName);
                        found = declarations is not null && declarations.Count > 0;
                        if (found)
                        {
                            CheckCompatibility(sName, declarations![0].SourceElement.DeclaredVisibility, Visibility);
                        }
                        break;
                    }
                case StandardNames.XslMode:
                    {
                        var mode = psm.RuleManager.ObtainMode(qName, false);
                        found = mode is not null;
                        if (found)
                        {
                            CheckCompatibility(sName, mode!.DeclaredVisibility, Visibility);
                        }
                        if (Visibility == Visibility.Abstract)
                        {
                            CompileError("The visibility of a mode cannot be abstract", "XTSE3025");
                        }
                        break;
                    }
                case StandardNames.XslFunction:
                    {
                        var pack = psm.StylesheetPackage;
                        if (test.Arity == -1)
                        {
                            for (var i = 0; i <= pack.MaxFunctionArity; i++)
                            {
                                sName = new SymbolicName.F(qName, i);
                                var fn = pack.GetComponent(sName);
                                if (fn is not null)
                                {
                                    found = true;
                                    CheckCompatibility(sName, ((UserFunction)fn.Actor).DeclaredVisibility, Visibility);
                                }
                            }
                        }
                        else
                        {
                            var fn = pack.GetComponent(sName);
                            found = fn is not null;
                            if (found)
                            {
                                CheckCompatibility(sName, ((UserFunction)fn!.Actor).DeclaredVisibility, Visibility);
                            }
                        }
                        break;
                    }
            }
            if (!found && !qName.Equals(new StructuredQName("saxon", NamespaceUri.Saxon, "error-name")))
            {
                CompileError("No " + sName + " exists in the containing package", "XTSE3020");
            }
        }
    }
}
