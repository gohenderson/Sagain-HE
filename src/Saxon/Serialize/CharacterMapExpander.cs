// Ported from net/sf/saxon/serialize/CharacterMapExpander.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>
/// A filter that applies a character map to text and attribute values, marking each
/// replacement with zero characters (unless told not to) so that the emitter doesn't escape it.
/// </summary>
internal class CharacterMapExpander(IReceiver next) : ProxyReceiver(next)
{
    /// <summary>The character map.</summary>
    public CharacterMap? CharacterMap { get; set; }

    /// <summary>Whether replacements are put between zero characters (true by default).</summary>
    public bool UseNullMarkers { get; set; } = true;

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        var atts2 = new List<AttributeInfo>(attributes.Count);
        foreach (var att in attributes)
        {
            var oldValue = StringView.Of(att.Value).Tidy();
            if (!ReceiverOption.Contains(att.Properties, ReceiverOption.DisableCharacterMaps))
            {
                var mapped = CharacterMap!.Map(oldValue, UseNullMarkers);
                if (!ReferenceEquals(mapped, oldValue))
                {
                    var p2 = (att.Properties | ReceiverOption.UseNullMarkers) & ~ReceiverOption.NoSpecialChars;
                    atts2.Add(new AttributeInfo(att.NodeName, att.Type, mapped.ToString(), att.Location, p2));
                }
                else
                {
                    atts2.Add(att);
                }
            }
            else
            {
                atts2.Add(att);
            }
        }
        NextReceiver.StartElement(elemName, type, SequenceTool.AttributeMapFromList(atts2), namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (!ReceiverOption.Contains(properties, ReceiverOption.DisableCharacterMaps))
        {
            var mapped = CharacterMap!.Map(chars, UseNullMarkers);
            if (!ReferenceEquals(mapped, chars))
            {
                properties = (properties | ReceiverOption.UseNullMarkers) & ~ReceiverOption.NoSpecialChars;
            }
            NextReceiver.Characters(mapped, location, properties);
        }
        else
        {
            NextReceiver.Characters(chars, location, properties);
        }
    }
}
