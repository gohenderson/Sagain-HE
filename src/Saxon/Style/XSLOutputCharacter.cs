// Ported from net/sf/saxon/style/XSLOutputCharacter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Serialize.CharCode;

namespace Sagain.Style;

/// <summary>An <c>xsl:output-character</c> element in the stylesheet, within an <c>xsl:character-map</c>.</summary>
internal sealed class XSLOutputCharacter : StyleElement
{
    /// <summary>The character to be replaced, as a code point.</summary>
    public int CodePoint { get; private set; } = -1;

    /// <summary>The string that replaces it.</summary>
    public string? ReplacementString { get; private set; }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "character":
                    switch (value.Length)
                    {
                        case 0:
                            CompileError("character attribute must not be zero-length", "XTSE0020");
                            CodePoint = 256; // for error recovery
                            break;
                        case 1:
                            CodePoint = value[0];
                            break;
                        case 2:
                            if (Utf16CharacterSet.IsHighSurrogate(value[0]) && Utf16CharacterSet.IsLowSurrogate(value[1]))
                            {
                                CodePoint = Utf16CharacterSet.CombinePair(value[0], value[1]);
                            }
                            else
                            {
                                CompileError("character attribute must be a single XML character", "XTSE0020");
                                CodePoint = 256; // for error recovery
                            }
                            break;
                        default:
                            CompileError("character attribute must be a single XML character", "XTSE0020");
                            CodePoint = 256; // for error recovery
                            break;
                    }
                    break;
                case "string":
                    ReplacementString = value;
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (CodePoint == -1)
        {
            ReportAbsence("character");
            CodePoint = 256; // for error recovery
            return;
        }
        if (ReplacementString is null)
        {
            ReportAbsence("string");
            ReplacementString = ""; // for error recovery
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (Parent is not XSLCharacterMap)
        {
            CompileError("xsl:output-character may appear only as a child of xsl:character-map", "XTSE0010");
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) => null;
}
