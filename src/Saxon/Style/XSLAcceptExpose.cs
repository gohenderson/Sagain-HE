// Ported from net/sf/saxon/style/XSLAcceptExpose.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using System.Globalization;
using Sagain.Om;
using Sagain.Pattern.QName;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// What <c>xsl:accept</c> and <c>xsl:expose</c> share: a kind of component, a list of names
/// (perhaps wildcards), and a visibility.
/// </summary>
internal abstract class XSLAcceptExpose : StyleElement
{
    private readonly HashSet<ComponentTest> _explicitComponentTests = [];
    private readonly HashSet<ComponentTest> _wildcardComponentTests = [];
    private Visibility _visibility = Visibility.Undefined;

    /// <summary>The visibility given to the components.</summary>
    public override Visibility Visibility => _visibility;

    /// <summary>The tests that name one component each.</summary>
    public ISet<ComponentTest> ExplicitComponentTests
    {
        get
        {
            PrepareAttributes();
            return _explicitComponentTests;
        }
    }

    /// <summary>The tests with wildcards.</summary>
    public ISet<ComponentTest> WildcardComponentTests
    {
        get
        {
            PrepareAttributes();
            return _wildcardComponentTests;
        }
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        if (_visibility != Visibility.Undefined)
        {
            return;
        }
        string? componentAtt = null;
        string? namesAtt = null;
        string? visibilityAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "names":
                    namesAtt = Whitespace.Trim(value);
                    break;
                case "component":
                    componentAtt = Whitespace.Trim(value);
                    break;
                case "visibility":
                    visibilityAtt = Whitespace.Trim(value);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (visibilityAtt is null)
        {
            ReportAbsence("visibility");
            _visibility = Visibility.Private;
        }
        else
        {
            _visibility = InterpretVisibilityValue(visibilityAtt, this is XSLAccept ? "ha" : "");
            if (_visibility == Visibility.Undefined)
            {
                _visibility = Visibility.Private; // fall back in case of errors
            }
        }
        var componentTypeCode = StandardNames.XslFunction;
        if (componentAtt is null)
        {
            ReportAbsence("component");
        }
        else
        {
            switch (componentAtt)
            {
                case "function":
                    componentTypeCode = StandardNames.XslFunction;
                    break;
                case "template":
                    componentTypeCode = StandardNames.XslTemplate;
                    break;
                case "variable":
                    componentTypeCode = StandardNames.XslVariable;
                    break;
                case "attribute-set":
                    componentTypeCode = StandardNames.XslAttributeSet;
                    break;
                case "mode":
                    componentTypeCode = StandardNames.XslMode;
                    break;
                case "*":
                    componentTypeCode = -1;
                    break;
                default:
                    CompileError("The component type is not one of the allowed names (function, template, variable, attribute-set, or mode)",
                                 "XTSE0020");
                    return;
            }
        }
        if (namesAtt is null)
        {
            ReportAbsence("names");
            namesAtt = "";
        }
        var wildcardCode = this is XSLAccept ? "XTSE3032" : "XTSE3022";
        foreach (var tok in namesAtt.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var hash = tok.LastIndexOf('#');
            if (hash > 0 && tok.IndexOf('}', hash) < 0)
            {
                // a '#' within a namespace URI of an EQName is ignored
                if (componentTypeCode == -1)
                {
                    CompileErrorInAttribute("When component='*' is specified, all names must be wildcards", wildcardCode, "names");
                }
                else if (componentTypeCode == StandardNames.XslFunction)
                {
                    var name = MakeQName(tok.Substring(0, hash), null, "names");
                    IQNameTest test = new SpecificQNameTest(new StructuredQName("", name.NamespaceUri, name.LocalPart), NamePool);
                    var arity = 0;
                    if (!int.TryParse(tok.Substring(hash + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out arity))
                    {
                        CompileErrorInAttribute("Malformed function arity in '" + tok + "'", "XTSE0020", "names");
                    }
                    _explicitComponentTests.Add(new ComponentTest(componentTypeCode, test, arity));
                }
                else
                {
                    CompileErrorInAttribute("Cannot specify arity for components other than functions", "XTSE3020", "names");
                }
            }
            else
            {
                var test = MakeQNameTest(tok, false, "names");
                if (test is SpecificQNameTest)
                {
                    if (componentTypeCode == -1)
                    {
                        CompileErrorInAttribute("When component='*' is specified, all names must be wildcards", wildcardCode, "names");
                    }
                    else if (componentTypeCode == StandardNames.XslFunction)
                    {
                        CompileErrorInAttribute("The name " + tok + " identifies a function, so the arity must be given (XSLT 3.0 erratum E36)",
                                                "XTSE3020", "names");
                    }
                    _explicitComponentTests.Add(new ComponentTest(componentTypeCode, test, -1));
                }
                else
                {
                    AddWildCardTest(componentTypeCode, test);
                }
            }
        }
    }

    private void AddWildCardTest(int componentTypeCode, IQNameTest test)
    {
        if (componentTypeCode == -1)
        {
            _wildcardComponentTests.Add(new ComponentTest(StandardNames.XslFunction, test, -1));
            _wildcardComponentTests.Add(new ComponentTest(StandardNames.XslTemplate, test, -1));
            _wildcardComponentTests.Add(new ComponentTest(StandardNames.XslVariable, test, -1));
            _wildcardComponentTests.Add(new ComponentTest(StandardNames.XslAttributeSet, test, -1));
            _wildcardComponentTests.Add(new ComponentTest(StandardNames.XslMode, test, -1));
        }
        else
        {
            _wildcardComponentTests.Add(new ComponentTest(componentTypeCode, test, -1));
        }
    }
}
