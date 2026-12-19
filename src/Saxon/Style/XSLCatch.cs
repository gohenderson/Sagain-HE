// Ported from net/sf/saxon/style/XSLCatch.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Pattern;
using Sagain.Pattern.QName;

namespace Sagain.Style;

/// <summary>An <c>xsl:catch</c> element, inside <c>xsl:try</c>.</summary>
internal class XSLCatch : StyleElement
{
    private Expression? _select;
    private IQNameTest _nameTest = AnyQNameTest.Instance;

    /// <inheritdoc/>
    public override bool IsInstruction => false;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool SeesAvuncularVariables() => false;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? errorAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            if (f == "select")
            {
                _select = MakeExpression(att.Value, att);
            }
            else if (f == "errors")
            {
                errorAtt = att.Value;
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (errorAtt is null)
        {
            _nameTest = AnyQNameTest.Instance;
        }
        else
        {
            var tests = ParseNameTests(errorAtt);
            if (tests.Count == 0)
            {
                CompileError("xsl:catch/@errors must not be empty");
            }
            _nameTest = tests.Count == 1 ? tests[0] : new UnionQNameTest(tests);
        }
    }

    // The Java's StringTokenizer over " \t\n\r", each token made a name test.
    private List<IQNameTest> ParseNameTests(string elements)
    {
        var result = new List<IQNameTest>();
        foreach (var token in elements.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries))
        {
            result.Add(MakeQNameTest(token, false, "errors"));
        }
        return result;
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _select = TypeCheck("select", _select);
        if (_select is not null && HasChildNodes)
        {
            CompileError("An xsl:catch element with a select attribute must be empty", "XTSE3150");
        }
        if (Parent is not XSLTry)
        {
            CompileError("xsl:catch may appear only as a child of xsl:try");
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        _select ??= CompileSequenceConstructor(compilation, decl, true);
        ((XSLTry)Parent!).AddCatchClause(_nameTest, _select);
        return null;
    }
}
