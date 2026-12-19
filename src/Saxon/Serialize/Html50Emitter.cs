// Ported from net/sf/saxon/serialize/HTML50Emitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>The emitter of the html output method for HTML 5.</summary>
internal class Html50Emitter : HtmlEmitter
{
    private static readonly HtmlTagHashSet EmptyTags = Html40Emitter.MakeEmptyTags(
        "area", "base", "basefont", "br", "col", "embed", "frame", "hr", "img", "input", "isindex", "keygen",
        "link", "meta", "param", "source", "track", "wbr");

    /// <summary>An emitter for HTML 5.</summary>
    public Html50Emitter()
    {
        Version = 5;
    }

    /// <inheritdoc/>
    protected override bool IsEmptyTag(string tag) => EmptyTags.Contains(tag);

    /// <inheritdoc/>
    protected override bool IsHtmlElement(INodeName name)
    {
        var uri = (name ?? throw new ArgumentNullException(nameof(name))).NamespaceUri;
        return uri.IsEmpty || uri.Equals(NamespaceUri.Xhtml);
    }

    /// <inheritdoc/>
    protected override void OpenDocument()
    {
        Version = 5;
        base.OpenDocument();
    }

    /// <inheritdoc/>
    protected override void WriteDocType(INodeName? name, string displayName, string? systemId, string? publicId)
    {
        try
        {
            if (systemId is null && publicId is null)
            {
                if (name is not null && HtmlTagHashSet.JavaEqualsIgnoreCase(name.LocalPart, "html"))
                {
                    Writer!.WriteAscii("<!DOCTYPE HTML>"u8);
                    if (OutputPropertiesValue!.GetProperty(OutputKeys.Indent, "yes") == "yes")
                    {
                        Writer.WriteAscii("\n"u8);
                    }
                }
            }
            else
            {
                base.WriteDocType(name, displayName, systemId, publicId);
            }
        }
        catch (IOException err)
        {
            throw new XPathException(err);
        }
    }

    /// <inheritdoc/>
    protected override bool WriteDocTypeWithNullSystemId() => true;

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (!Started)
        {
            OpenDocument();
            var systemId = OutputPropertiesValue!.GetProperty(OutputKeys.DoctypeSystem);
            var publicId = OutputPropertiesValue.GetProperty(OutputKeys.DoctypePublic);
            if (systemId == "")
            {
                systemId = null;
            }
            if (publicId == "")
            {
                publicId = null;
            }
            WriteDocType(elemName, "html", systemId, publicId);
            Started = true;
        }
        base.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }
        if (!Started)
        {
            OpenDocument();
        }
        var t = data.Tidy();
        if (IsQt40)
        {
            try
            {
                Writer!.Write("<!--?");
                Writer.Write(System.Text.RegularExpressions.Regex.Replace(name, "-(?=-)", "- "));
                if (!t.IsEmpty)
                {
                    Writer.Write(new UnicodeChar(32));
                    Writer.Write(System.Text.RegularExpressions.Regex.Replace(t.ToString(), "-(?=-)", "- "));
                }
                Writer.Write("?-->");
            }
            catch (IOException e)
            {
                throw new XPathException(e);
            }
        }
        else
        {
            base.ProcessingInstruction(name, data, location, properties);
        }
    }

    /// <inheritdoc/>
    protected override bool RejectControlCharacters() => false;
}
