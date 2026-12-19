// Ported from net/sf/saxon/serialize/CharacterMapIndex.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Serialize;

/// <summary>The character maps known to a serialization, by name.</summary>
internal class CharacterMapIndex : IEnumerable<CharacterMap>
{
    private Dictionary<StructuredQName, CharacterMap> _index = new(10);

    /// <summary>The character map with a name, or null.</summary>
    /// <param name="name">The name.</param>
    public CharacterMap? GetCharacterMap(StructuredQName name) =>
        _index.TryGetValue(name ?? throw new ArgumentNullException(nameof(name)), out var map) ? map : null;

    /// <summary>Adds (or replaces) a character map.</summary>
    /// <param name="name">The name.</param>
    /// <param name="charMap">The map.</param>
    public void PutCharacterMap(StructuredQName name, CharacterMap charMap) =>
        _index[name ?? throw new ArgumentNullException(nameof(name))] = charMap;

    /// <inheritdoc/>
    public IEnumerator<CharacterMap> GetEnumerator() => _index.Values.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Whether there are no character maps.</summary>
    public bool IsEmpty => _index.Count == 0;

    /// <summary>A copy, which can be added to without changing this one.</summary>
    public CharacterMapIndex Copy() => new() { _index = new Dictionary<StructuredQName, CharacterMap>(_index) };

    /// <summary>
    /// A filter that applies the named character maps (combined, if more than one), or null
    /// if the list names none.
    /// </summary>
    /// <param name="useMaps">The maps' names, as Clark names separated by whitespace.</param>
    /// <param name="next">The receiver the filter passes events to.</param>
    /// <param name="sf">The serializer factory, which makes the filter.</param>
    /// <exception cref="XPathException">A map isn't defined (SEPM0016).</exception>
    public CharacterMapExpander? MakeCharacterMapExpander(string useMaps, IReceiver next, SerializerFactory sf)
    {
        if (useMaps is null)
        {
            throw new ArgumentNullException(nameof(useMaps));
        }
        if (sf is null)
        {
            throw new ArgumentNullException(nameof(sf));
        }
        CharacterMapExpander? characterMapExpander = null;
        var characterMaps = new List<CharacterMap>(5);
        foreach (var expandedName in useMaps.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries))
        {
            var qName = StructuredQName.FromClarkName(expandedName);
            var map = GetCharacterMap(qName)
                ?? throw new XPathException("Character map '" + expandedName + "' has not been defined", "SEPM0016");
            characterMaps.Add(map);
        }
        if (characterMaps.Count > 0)
        {
            characterMapExpander = sf.NewCharacterMapExpander(next);
            if (characterMaps.Count == 1)
            {
                characterMapExpander.CharacterMap = characterMaps[0];
            }
            else
            {
                var name = new StructuredQName("saxon", NamespaceUri.Saxon, "combined-character-map");
                characterMapExpander.CharacterMap = new CharacterMap(characterMaps, name);
            }
        }
        return characterMapExpander;
    }
}
