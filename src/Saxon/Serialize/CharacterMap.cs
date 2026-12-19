// Ported from net/sf/saxon/serialize/CharacterMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>
/// A character map (XSLT's <c>xsl:character-map</c>, or the serialization parameter
/// <c>use-character-maps</c>): each mapped character is written as its string, without
/// escaping.
/// </summary>
/// <remarks>
/// The Java's <c>export</c>, for exporting compiled stylesheets, comes with XSLT.
/// </remarks>
internal class CharacterMap
{
    private readonly Dictionary<int, string> _charMap;
    private int _min = int.MaxValue; // the lowest mapped character
    private int _max; // the highest mapped character
    private bool _mapsWhitespace;

    /// <summary>A character map from a map of code points to strings.</summary>
    /// <param name="name">The map's name.</param>
    /// <param name="map">The mapping.</param>
    public CharacterMap(StructuredQName name, Dictionary<int, string> map)
    {
        Name = name;
        _charMap = map ?? throw new ArgumentNullException(nameof(map));
        Init();
    }

    /// <summary>A character map that combines others (a later map's entry wins).</summary>
    /// <param name="list">The maps.</param>
    /// <param name="combinedName">The combined map's name.</param>
    public CharacterMap(IEnumerable<CharacterMap> list, StructuredQName combinedName)
    {
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        Name = combinedName;
        _charMap = new Dictionary<int, string>(64);
        foreach (var map in list)
        {
            foreach (var e in map._charMap)
            {
                _charMap[e.Key] = e.Value;
            }
        }
        Init();
    }

    private void Init()
    {
        foreach (var next in _charMap.Keys)
        {
            if (next < _min)
            {
                _min = next;
            }
            if (next > _max)
            {
                _max = next;
            }
            if (!_mapsWhitespace && Whitespace.IsWhite(next))
            {
                _mapsWhitespace = true;
            }
        }
        if (_min > 0xD800)
        {
            _min = 0xD800;
        }
    }

    /// <summary>The map's name.</summary>
    public StructuredQName Name { get; }

    /// <summary>The mapping, from code points to strings.</summary>
    public IReadOnlyDictionary<int, string> Mapping => _charMap;

    /// <summary>
    /// Maps the characters of a string; if <paramref name="insertNulls"/>, each replacement is
    /// put between zero characters, which tell the emitter not to escape it.
    /// </summary>
    /// <param name="input">The string.</param>
    /// <param name="insertNulls">Whether to mark the replacements.</param>
    /// <returns>The mapped string; the same object if nothing is mapped.</returns>
    public UnicodeString Map(UnicodeString input, bool insertNulls)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (!_mapsWhitespace && input is WhitespaceString)
        {
            return input;
        }
        var move = input.IndexWhere(c => c >= _min && c <= _max, 0) >= 0;
        if (!move)
        {
            return input;
        }
        var tb = TwineBuilder.Make(input.Length32);
        foreach (var c in input.CodePoints())
        {
            if (c >= _min && c <= _max && _charMap.TryGetValue(c, out var rep))
            {
                tb = insertNulls ? tb.Append(0).Append(rep).Append(0) : tb.Append(rep);
            }
            else
            {
                tb = tb.Append(c);
            }
        }
        return tb.ToUnicodeString();
    }
}
