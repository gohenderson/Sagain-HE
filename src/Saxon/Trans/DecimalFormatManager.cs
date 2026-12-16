// Ported from net/sf/saxon/trans/DecimalFormatManager.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;

namespace Sagain.Trans;

/// <summary>The decimal formats of a stylesheet, query or XPath static context: the default one and the named ones.</summary>
internal class DecimalFormatManager
{
    private readonly Dictionary<StructuredQName, DecimalSymbols> _formatTable = new(10);
    private readonly HostLanguage _language;
    private readonly int _languageLevel;

    /// <summary>A manager with only the default decimal format.</summary>
    /// <param name="language">The host language, which chooses the error codes.</param>
    /// <param name="languageLevel">The language version, times ten.</param>
    public DecimalFormatManager(HostLanguage language, int languageLevel)
    {
        DefaultDecimalFormat = new DecimalSymbols(language, languageLevel);
        _language = language;
        _languageLevel = languageLevel;
    }

    /// <summary>The default (unnamed) decimal format.</summary>
    public DecimalSymbols DefaultDecimalFormat { get; }

    /// <summary>A named decimal format, or null if there's none of that name.</summary>
    /// <param name="qName">The name.</param>
    public DecimalSymbols? GetNamedDecimalFormat(StructuredQName qName) =>
        _formatTable.TryGetValue(qName, out var ds) ? ds : null;

    /// <summary>A named decimal format, made with the default symbols if there's none of that name.</summary>
    /// <param name="qName">The name.</param>
    public DecimalSymbols ObtainNamedDecimalFormat(StructuredQName qName)
    {
        if (!_formatTable.TryGetValue(qName, out var ds))
        {
            ds = new DecimalSymbols(_language, _languageLevel);
            _formatTable[qName] = ds;
        }
        return ds;
    }

    /// <summary>The names of the named decimal formats.</summary>
    public IEnumerable<StructuredQName> DecimalFormatNames => _formatTable.Keys;

    /// <summary>Checks each decimal format's consistency.</summary>
    /// <exception cref="XPathException">One is inconsistent.</exception>
    public void CheckConsistency()
    {
        DefaultDecimalFormat.CheckConsistency(null);
        foreach (var entry in _formatTable)
        {
            entry.Value.CheckConsistency(entry.Key);
        }
    }
}
