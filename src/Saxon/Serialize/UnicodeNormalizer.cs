// Ported from net/sf/saxon/serialize/UnicodeNormalizer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.JavaText;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>
/// A filter that applies Unicode normalization to text and attribute values (the
/// normalization-form serialization parameter), leaving alone what's between zero characters.
/// </summary>
/// <remarks>Java's <c>java.text.Normalizer</c> is the port's <see cref="JavaNormalizer"/>.</remarks>
internal class UnicodeNormalizer : ProxyReceiver
{
    /// <summary>A normalizer for a form.</summary>
    /// <param name="form">NFC, NFD, NFKC or NFKD.</param>
    /// <param name="next">The next receiver.</param>
    /// <exception cref="XPathException">The form isn't one of these (SESU0011).</exception>
    public UnicodeNormalizer(string form, IReceiver next)
        : base(next)
    {
        NormalizationForm = form switch
        {
            "NFC" => NormalizationForm.FormC,
            "NFD" => NormalizationForm.FormD,
            "NFKC" => NormalizationForm.FormKC,
            "NFKD" => NormalizationForm.FormKD,
            _ => throw new XPathException("Unknown normalization form " + form, "SESU0011"),
        };
    }

    /// <summary>The normalization form.</summary>
    public NormalizationForm NormalizationForm { get; }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        var am2 = (attributes ?? throw new ArgumentNullException(nameof(attributes))).Apply(attInfo =>
        {
            var newValue = Normalize(StringView.Of(attInfo.Value),
                ReceiverOption.Contains(attInfo.Properties, ReceiverOption.UseNullMarkers)).ToString();
            return new AttributeInfo(attInfo.NodeName, attInfo.Type, newValue, attInfo.Location, attInfo.Properties);
        });
        NextReceiver.StartElement(elemName, type, am2, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (Whitespace.IsAllWhite(chars))
        {
            NextReceiver.Characters(chars, location, properties);
        }
        else
        {
            NextReceiver.Characters(Normalize(chars, ReceiverOption.Contains(properties, ReceiverOption.UseNullMarkers)),
                location, properties);
        }
    }

    /// <summary>Normalizes a string, leaving alone what's between pairs of zero characters if asked.</summary>
    /// <param name="input">The string.</param>
    /// <param name="containsNullMarkers">Whether it has zero characters marking character map replacements.</param>
    public UnicodeString Normalize(UnicodeString input, bool containsNullMarkers)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (input is WhitespaceString)
        {
            return input;
        }
        var t = input.Tidy();
        if (containsNullMarkers)
        {
            var output = new StringBuilder(t.Length32);
            var s = input.ToString();
            var start = 0;
            var nextNull = s.IndexOf((char)0);
            while (nextNull >= 0)
            {
                output.Append(JavaNormalizer.Normalize(s.Substring(start, nextNull - start), NormalizationForm));
                output.Append((char)0);
                start = nextNull + 1;
                nextNull = s.IndexOf((char)0, start);
                output.Append(s, start, nextNull - start);
                output.Append((char)0);
                start = nextNull + 1;
                nextNull = s.IndexOf((char)0, start);
            }
            output.Append(JavaNormalizer.Normalize(s.Substring(start), NormalizationForm));
            return StringView.Tidy(output.ToString());
        }
        return StringView.Tidy(JavaNormalizer.Normalize(input.ToString(), NormalizationForm));
    }
}
