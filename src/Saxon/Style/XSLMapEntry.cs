// Ported from net/sf/saxon/style/XSLMapEntry.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Ma.Map;

namespace Sagain.Style;

/// <summary>An <c>xsl:map-entry</c> instruction.</summary>
/// <remarks>As with <see cref="XSLMap"/>, the Java's <c>AutoDocumentInhibitor</c> and strict
/// streamability handling aren't ported.</remarks>
internal class XSLMapEntry : StyleElement
{
    private Expression? _key;
    private Expression? _select;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? keyAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            if (f == "key")
            {
                keyAtt = att.Value;
                _key = MakeExpression(keyAtt, att);
            }
            else if (f == "select")
            {
                _select = MakeExpression(att.Value, att);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (keyAtt is null)
        {
            ReportAbsence("key");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _key = TypeCheck("key", _key);
        _select = TypeCheck("select", _select);
        if (_select is not null)
        {
            foreach (var kid in Children())
            {
                if (kid is not XSLFallback)
                {
                    CompileError("An xsl:map-entry element with a select attribute must be empty", "XTSE3280");
                    return;
                }
            }
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (_select is null)
        {
            _select = CompileSequenceConstructor(compilation, decl, false) ?? Literal.MakeEmptySequence();
            _select = _select.Simplify();
        }
        return MapFunctionSet.GetInstance(31).MakeFunction("entry", 2).MakeFunctionCall(_key!, _select);
    }
}
