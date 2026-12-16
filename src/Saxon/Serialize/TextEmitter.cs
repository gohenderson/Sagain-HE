// Ported from net/sf/saxon/serialize/TEXTEmitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Api;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize.CharCode;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>The emitter of the text output method: writes the text, and nothing else.</summary>
/// <remarks>
/// <c>saxon:newline</c> replaces each newline literally; the Java uses it as the replacement
/// of a regular expression, so a backslash is dropped and <c>$1</c> throws there
/// (SAXON-BUGS.md 60).
/// </remarks>
internal class TextEmitter : XmlEmitter
{
    private string? _newlineRepresentation;

    /// <inheritdoc/>
    public override void Open()
    {
    }

    /// <inheritdoc/>
    protected override void OpenDocument()
    {
        CharacterSet ??= Utf8CharacterSet.Instance;
        var props = OutputPropertiesValue!;
        var encoding = props.GetProperty(OutputKeys.Encoding);
        if (encoding is null || string.Equals(encoding, "utf8", StringComparison.OrdinalIgnoreCase))
        {
            encoding = "UTF-8";
        }
        var byteOrderMark = props.GetProperty(SaxonOutputKeys.ByteOrderMark);
        var nl = props.GetProperty(SaxonOutputKeys.Newline);
        if (nl is not null && nl != "\n")
        {
            _newlineRepresentation = nl;
        }
        if (byteOrderMark == "yes" && (
                string.Equals(encoding, "UTF-8", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(encoding, "UTF-16LE", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(encoding, "UTF-16BE", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                Writer!.WriteCodePoint(0xFEFF);
            }
            catch (IOException)
            {
                // ignore it
            }
        }
        Started = true;
    }

    /// <summary>Does nothing: text output has no XML declaration.</summary>
    public override void WriteDeclaration()
    {
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (!Started)
        {
            OpenDocument();
        }
        if (!ReceiverOption.Contains(properties, ReceiverOption.NoSpecialChars))
        {
            var badchar = TestCharacters(chars);
            if (badchar != 0)
            {
                throw new XPathException(
                    "Output character not available in this encoding (x" + badchar.ToString("x", CultureInfo.InvariantCulture) + ")", "SERE0008");
            }
        }
        if (_newlineRepresentation is not null)
        {
            chars = StringView.Of(chars.ToString().Replace("\n", _newlineRepresentation));
        }
        try
        {
            Writer!.Write(chars);
        }
        catch (IOException err)
        {
            throw new XPathException(err);
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties) => PreviousAtomic = false;

    /// <inheritdoc/>
    public override void EndElement()
    {
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
    }
}
