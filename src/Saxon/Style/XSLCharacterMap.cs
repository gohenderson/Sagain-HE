// Ported from net/sf/saxon/style/XSLCharacterMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// An <c>xsl:character-map</c> declaration in the stylesheet: a named character map, used by
/// <c>use-character-maps</c> on <c>xsl:output</c>, <c>xsl:result-document</c> or another
/// character map.
/// </summary>
internal sealed class XSLCharacterMap : StyleElement
{
    private string? _use;
    private List<XSLCharacterMap>? _characterMapElements;
    private bool _validated;

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <summary>The name of the character map.</summary>
    public StructuredQName CharacterMapName =>
        ObjectName ?? MakeQName(GetAttributeValue(NamespaceUri.Null, "name")!, null, "name");

    /// <summary>
    /// Whether the character map is redundant, because another with the same name has higher
    /// import precedence.
    /// </summary>
    public bool IsRedundant { get; private set; }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? name = null;
        _use = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            var f = attName.DisplayName;
            if (f == "name")
            {
                name = Whitespace.Trim(value);
            }
            else if (f == "use-character-maps")
            {
                _use = value;
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (name is null)
        {
            ReportAbsence("name");
            name = "unnamedCharacterMap_" + GetHashCode();
        }
        ObjectName = MakeQName(name, null, "name");
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (_validated)
        {
            return;
        }

        // check that this is a top-level declaration
        CheckTopLevel("XTSE0010", false);

        // check that the only children are xsl:output-character elements
        foreach (var child in Children())
        {
            if (child is not XSLOutputCharacter)
            {
                CompileError("Only xsl:output-character is allowed within xsl:character-map", "XTSE0010");
            }
        }

        // check that there isn't another character-map with the same name and import
        // precedence
        var psm = PrincipalStylesheetModule;
        var other = psm.GetCharacterMap(ObjectName!);
        if (other is not null && other.SourceElement != this)
        {
            if (decl!.Precedence == other.Precedence)
            {
                CompileError("There are two character-maps with the same name and import precedence", "XTSE1580");
            }
            else if (decl.Precedence < other.Precedence)
            {
                IsRedundant = true;
            }
        }

        // validate the use-character-maps attribute
        if (_use is not null)
        {
            // identify any character maps that this one refers to
            _characterMapElements = new List<XSLCharacterMap>(5);
            foreach (var displayname in Tokens(_use))
            {
                try
                {
                    var parts = NameChecker.GetQNameParts(displayname);
                    var uri = GetUriForPrefix(parts[0], false);
                    if (uri is null)
                    {
                        CompileError("Undeclared namespace prefix " + Err.Wrap(parts[0]) + " in character map name", "XTSE0280");
                    }
                    var qn = new StructuredQName(parts[0], uri ?? NamespaceUri.Null, parts[1]);
                    var charMapDecl = psm.GetCharacterMap(qn);
                    if (charMapDecl is null)
                    {
                        CompileError("No character-map named '" + displayname + "' has been defined", "XTSE1590");
                    }
                    else
                    {
                        _characterMapElements.Add((XSLCharacterMap)charMapDecl.SourceElement);
                    }
                }
                catch (QNameException err)
                {
                    CompileError("Invalid character-map name. " + err.Message, "XTSE1590");
                }
            }

            // check for circularity
            foreach (var characterMapElement in _characterMapElements)
            {
                characterMapElement.CheckCircularity(this);
            }
        }
        _validated = true;
    }

    private void CheckCircularity(XSLCharacterMap origin)
    {
        if (this == origin)
        {
            CompileError("The definition of the character map is circular", "XTSE1600");
            _characterMapElements = null; // for error recovery
        }
        else
        {
            if (!_validated)
            {
                // if this character map isn't validated yet, we don't check it for circularity
                // The circularity will be detected when the last character map in the cycle
                // gets validated
                return;
            }
            if (_characterMapElements is not null)
            {
                foreach (var characterMapElement in _characterMapElements)
                {
                    characterMapElement.CheckCircularity(origin);
                }
            }
        }
    }

    /// <summary>Assembles the character map: adds its mappings, and those of the maps it uses, to a map.</summary>
    /// <param name="map">The map, from code points to their replacements.</param>
    public void Assemble(Dictionary<int, string> map)
    {
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }
        if (_characterMapElements is not null)
        {
            foreach (var charmap in _characterMapElements)
            {
                charmap.Assemble(map);
            }
        }
        // The Java casts each child to XSLOutputCharacter, and fails on any other child before
        // validation reports it (SAXON-BUGS.md, 82); other children are left to validation.
        foreach (var childNode in Children())
        {
            if (childNode is not XSLOutputCharacter oc)
            {
                continue;
            }
            map[oc.CodePoint] = oc.ReplacementString!;
        }
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        // no action
    }
}
