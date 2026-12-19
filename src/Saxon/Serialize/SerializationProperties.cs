// Ported from net/sf/saxon/serialize/SerializationProperties.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Str;

namespace Sagain.Serialize;

/// <summary>
/// A set of serialization parameters: the parameters themselves, and the character maps that
/// use-character-maps can name.
/// </summary>
/// <remarks>
/// The Java's validation factory (a filter for schema validation of the output) comes with
/// schema awareness, which Saxon-HE hasn't got.
/// </remarks>
internal class SerializationProperties
{
    /// <summary>No parameters.</summary>
    public SerializationProperties()
        : this(new OutputProperties())
    {
    }

    /// <summary>Some parameters, with no character maps.</summary>
    /// <param name="props">The parameters.</param>
    public SerializationProperties(OutputProperties props)
    {
        Properties = props ?? throw new ArgumentNullException(nameof(props));
    }

    /// <summary>Some parameters, and character maps.</summary>
    /// <param name="props">The parameters.</param>
    /// <param name="charMapIndex">The character maps, or null.</param>
    public SerializationProperties(OutputProperties props, CharacterMapIndex? charMapIndex)
        : this(props)
    {
        CharacterMapIndex = charMapIndex;
    }

    /// <summary>The parameters.</summary>
    public OutputProperties Properties { get; }

    /// <summary>The character maps, or null.</summary>
    public CharacterMapIndex? CharacterMapIndex { get; }

    /// <summary>Sets a parameter.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="value">Its value.</param>
    public void SetProperty(string name, string value) => Properties.SetProperty(name, value);

    /// <summary>A parameter's value, or null.</summary>
    /// <param name="name">Its name.</param>
    public string? GetProperty(string name) => Properties.GetProperty(name);

    /// <summary>
    /// The sequence normalizer for these parameters: items separated by the item-separator, or
    /// else adjacent atomic values by a space.
    /// </summary>
    /// <param name="next">The receiver it passes the document to.</param>
    public SequenceNormalizer MakeSequenceNormalizer(IReceiver next)
    {
        var itemSeparator = Properties.GetProperty(SaxonOutputKeys.ItemSeparator);
        return itemSeparator is null or "#absent"
            ? new SequenceNormalizerWithSpaceSeparator(next)
            : new SequenceNormalizerWithItemSeparator(next, StringView.Of(itemSeparator));
    }

    /// <summary>
    /// These parameters, with defaults for those not set here (the lists cdata-section-elements,
    /// suppress-indentation and use-character-maps are combined); neither set is changed.
    /// </summary>
    /// <param name="defaults">The defaults.</param>
    public SerializationProperties CombineWith(SerializationProperties defaults)
    {
        if (defaults is null)
        {
            throw new ArgumentNullException(nameof(defaults));
        }
        var charMap = CharacterMapIndex;
        if (charMap is null || charMap.IsEmpty)
        {
            charMap = defaults.CharacterMapIndex;
        }
        var props = new OutputProperties(defaults.Properties);
        foreach (var prop in Properties.PropertyNames)
        {
            var value = Properties.GetProperty(prop)!;
            if (prop is OutputKeys.CdataSectionElements or SaxonOutputKeys.SuppressIndentation or SaxonOutputKeys.UseCharacterMaps)
            {
                var existing = defaults.GetProperty(prop);
                if (existing is null || existing == value)
                {
                    props.SetProperty(prop, value);
                }
                else
                {
                    props.SetProperty(prop, existing + " " + value);
                    if (prop == SaxonOutputKeys.UseCharacterMaps)
                    {
                        var charMapIndex2 = charMap!.Copy();
                        foreach (var map in defaults.CharacterMapIndex!)
                        {
                            charMapIndex2.PutCharacterMap(map.Name, map);
                        }
                        charMap = charMapIndex2;
                    }
                }
            }
            else
            {
                props.SetProperty(prop, value);
            }
        }
        return new SerializationProperties(props, charMap);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var k in Properties.PropertyNames)
        {
            sb.Append(k).Append('=').Append(Properties.GetProperty(k)).Append(' ');
        }
        if (CharacterMapIndex is not null)
        {
            foreach (var cm in CharacterMapIndex)
            {
                sb.Append(cm.Name.EQName).Append("={").Append(cm).Append("} ");
            }
        }
        return sb.ToString();
    }
}
