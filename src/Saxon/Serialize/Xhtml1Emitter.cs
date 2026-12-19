// Ported from net/sf/saxon/serialize/XHTML1Emitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;

namespace Sagain.Serialize;

/// <summary>The emitter of the xhtml output method for XHTML 1: XML, with HTML's empty elements written as <c>&lt;br /&gt;</c>.</summary>
internal class Xhtml1Emitter : XmlEmitter
{
    private static readonly HashSet<string> EmptyTags1 =
    [
        "area", "base", "basefont", "br", "col", "embed", "frame", "hr", "img", "input", "isindex", "link", "meta", "param",
    ];

    private static bool IsRecognizedHtmlElement(INodeName name) => name.HasUri(NamespaceUri.Xhtml);

    /// <inheritdoc/>
    protected override void WriteEmptyElementTagCloser(string displayName, INodeName? nameCode)
    {
        if (nameCode is not null && IsRecognizedHtmlElement(nameCode) && EmptyTags1.Contains(nameCode.LocalPart))
        {
            Writer!.WriteAscii(StringConstants.EmptyTagEndXhtml);
        }
        else
        {
            Writer!.WriteAscii(StringConstants.EmptyTagMiddle);
            Writer.Write(displayName);
            Writer.WriteCodePoint('>');
        }
    }
}
