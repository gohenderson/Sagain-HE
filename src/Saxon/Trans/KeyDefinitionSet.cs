// Ported from net/sf/saxon/trans/KeyDefinitionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;

namespace Sagain.Trans;

/// <summary>
/// The <c>xsl:key</c> declarations that share a name: together they make one key, with one index
/// for each document.
/// </summary>
internal class KeyDefinitionSet
{
    private readonly List<KeyDefinition> _keyDefinitions = new(3);

    /// <summary>Creates an empty set.</summary>
    /// <param name="keyName">The key's name.</param>
    /// <param name="keySetNumber">A number unique among the sets in a <see cref="KeyManager"/>.</param>
    public KeyDefinitionSet(StructuredQName keyName, int keySetNumber)
    {
        KeyName = keyName;
        KeySetNumber = keySetNumber;
    }

    /// <summary>Adds a definition to the set, unless an identical one is already there.</summary>
    /// <param name="keyDef">The definition.</param>
    /// <exception cref="XPathException">XTSE1220 or XTSE1222: it conflicts with the others.</exception>
    public void AddKeyDefinition(KeyDefinition keyDef)
    {
        if (keyDef is null)
        {
            throw new ArgumentNullException(nameof(keyDef));
        }
        if (_keyDefinitions.Count == 0)
        {
            CollationName = keyDef.CollationName;
            IsComposite = keyDef.IsComposite;
        }
        else
        {
            if ((CollationName is null && keyDef.CollationName is not null) ||
                (CollationName is not null && CollationName != keyDef.CollationName))
            {
                throw new XPathException("All keys with the same name must use the same collation", "XTSE1220");
            }
            if (keyDef.IsComposite != IsComposite)
            {
                throw new XPathException("All keys with the same name must have the same value for @composite", "XTSE1222");
            }
            // ignore this key definition if it is a duplicate of another already present
            foreach (var other in _keyDefinitions)
            {
                if (keyDef.Match.IsEqual(other.Match) && keyDef.Body!.IsEqual(other.Body!))
                {
                    return;
                }
            }
        }
        if (keyDef.IsBackwardsCompatible)
        {
            IsBackwardsCompatible = true;
        }
        if (keyDef.IsRangeKey)
        {
            IsRangeKey = true;
        }
        _keyDefinitions.Add(keyDef);
    }

    /// <summary>The key's name.</summary>
    public StructuredQName KeyName { get; }

    /// <summary>The collation's URI, or null for the codepoint collation.</summary>
    public string? CollationName { get; private set; }

    /// <summary>Whether the key is composite.</summary>
    public bool IsComposite { get; private set; }

    /// <summary>The set's number, unique within its <see cref="KeyManager"/>.</summary>
    public int KeySetNumber { get; }

    /// <summary>The definitions.</summary>
    public IReadOnlyList<KeyDefinition> KeyDefinitions => _keyDefinitions;

    /// <summary>Whether any of the definitions is in XPath 1.0 compatibility mode.</summary>
    public bool IsBackwardsCompatible { get; private set; }

    /// <summary>Whether any of the definitions is a range key.</summary>
    public bool IsRangeKey { get; private set; }

    /// <summary>
    /// Whether an index built for the key can be reused across transformations (false if the key
    /// depends on global variables or other components).
    /// </summary>
    public bool IsReusable { get; set; } = true;
}
