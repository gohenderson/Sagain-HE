// Ported from net/sf/saxon/style/XSLDecimalFormat.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:decimal-format</c> declaration.</summary>
internal class XSLDecimalFormat : StyleElement
{
    private readonly Dictionary<string, UnicodeString> _decimalProperties = new(10);
    private bool _prepared;
    private string? _name;
    private DecimalSymbols? _symbols;

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        if (_prepared)
        {
            return;
        }
        _prepared = true;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            switch (f)
            {
                case "name":
                    _name = Whitespace.Trim(att.Value);
                    break;
                case "decimal-separator":
                case "grouping-separator":
                case "infinity":
                case "minus-sign":
                case "NaN":
                case "percent":
                case "per-mille":
                case "zero-digit":
                case "digit":
                case "exponent-separator":
                case "pattern-separator":
                    _decimalProperties[f] = StringView.Of(att.Value);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        CheckTopLevel("XTSE0010", false);
        CheckEmpty();
        var precedence = decl.Precedence;
        if (_symbols is null)
        {
            return; // error already reported
        }
        foreach (var pair in _decimalProperties)
        {
            _symbols.SetProperty(pair.Key, pair.Value, precedence);
        }
    }

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        PrepareAttributes();
        var dfm = Compilation.PrincipalStylesheetModule!.DecimalFormatManager;
        if (_name is null)
        {
            _symbols = dfm.DefaultDecimalFormat;
        }
        else
        {
            var formatName = MakeQName(_name, null, "name");
            _symbols = dfm.ObtainNamedDecimalFormat(formatName);
            _symbols.SetHostLanguage(HostLanguage.XSLT, 30);
        }
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        // Nothing to do: the formats are used when format-number calls are compiled.
    }
}
