// Ported from net/sf/saxon/serialize/HTML40Emitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>The emitter of the html output method for HTML 4.0 and 4.01.</summary>
internal class Html40Emitter : HtmlEmitter
{
    private static readonly HtmlTagHashSet EmptyTags = MakeEmptyTags(
        "area", "base", "basefont", "br", "col", "embed", "frame", "hr", "img", "input", "isindex", "link", "meta", "param");

    internal static HtmlTagHashSet MakeEmptyTags(params string[] tags)
    {
        var set = new HtmlTagHashSet(31);
        foreach (var tag in tags)
        {
            set.Add(tag);
        }
        return set;
    }

    /// <inheritdoc/>
    protected override bool IsEmptyTag(string tag) => EmptyTags.Contains(tag);

    /// <inheritdoc/>
    protected override bool IsHtmlElement(INodeName name) =>
        (name ?? throw new ArgumentNullException(nameof(name))).HasUri(NamespaceUri.Null);

    /// <inheritdoc/>
    protected override void OpenDocument()
    {
        var props = OutputPropertiesValue ??= new OutputProperties();
        var versionProperty = props.GetProperty(SaxonOutputKeys.HtmlVersion) ?? props.GetProperty(OutputKeys.Version);
        if (versionProperty is not null)
        {
            if (versionProperty is "4.0" or "4.01")
            {
                Version = 4;
            }
            else
            {
                throw new XPathException("Unsupported HTML version: " + versionProperty).WithErrorCode("SESU0013");
            }
        }
        base.OpenDocument();
    }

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
            if (systemId is not null || publicId is not null)
            {
                WriteDocType(null, "html", systemId, publicId);
            }
            Started = true;
        }
        base.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    protected override bool RejectControlCharacters() => true;
}
