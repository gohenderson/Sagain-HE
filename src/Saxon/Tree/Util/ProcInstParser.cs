// Ported from net/sf/saxon/tree/util/ProcInstParser.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Trans;

namespace Sagain.Tree.Util;

/// <summary>
/// Reads the pseudo-attributes in a processing instruction's data, the syntax of "Associating
/// Style Sheets with XML Documents".
/// </summary>
/// <remarks>
/// As in the Java, the data is parsed as the attributes of an element, <c>&lt;e data/&gt;</c>,
/// with an XML parser that isn't namespace-aware. The Java keeps a pool of SAX parsers; the port
/// makes an <see cref="XmlTextReader"/> each time, which reads no DTD and fetches nothing.
/// </remarks>
internal static class ProcInstParser
{
    /// <summary>
    /// Gets a pseudo-attribute. This is useful only if the processing instruction's data uses
    /// pseudo-attribute syntax, which it doesn't have to.
    /// </summary>
    /// <param name="content">The processing instruction's data.</param>
    /// <param name="name">The pseudo-attribute's name.</param>
    /// <returns>The pseudo-attribute's value, or null if it isn't there.</returns>
    /// <exception cref="XPathException">The syntax isn't valid (SXCH0005).</exception>
    public static string? GetPseudoAttribute(string content, string name)
    {
        try
        {
            // Not namespace-aware, as the Java's SAX parser isn't, so "x:name" is a name like any other
            using var reader = new XmlTextReader(new StringReader("<e " + content + "/>"))
            {
                Namespaces = false,
                Normalization = true,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
            };
            string? result = null;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    result ??= reader.GetAttribute(name);
                }
            }
            return result;
        }
        catch (XmlException)
        {
            throw new XPathException("Invalid syntax for pseudo-attributes: '" + content + "'. ", SaxonErrorCode.SXCH0005);
        }
    }
}
