// Ported from net/sf/saxon/serialize/XHTMLPrefixRemover.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>
/// A filter for HTML5 output that takes the prefixes off elements in the XHTML, SVG and
/// MathML namespaces, making the namespace the default instead.
/// </summary>
internal class XhtmlPrefixRemover(IReceiver next) : ProxyReceiver(next)
{
    private static bool IsSpecial(NamespaceUri uri) =>
        uri.Equals(NamespaceUri.Xhtml) || uri.Equals(NamespaceUri.Svg) || uri.Equals(NamespaceUri.Mathml);

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        if (namespaces is null)
        {
            throw new ArgumentNullException(nameof(namespaces));
        }
        var ns2 = namespaces;
        foreach (var ns in namespaces)
        {
            if (IsSpecial(ns.NamespaceUri))
            {
                ns2 = ns2.Remove(ns.Prefix);
            }
        }
        var uri = elemName.NamespaceUri;
        if (IsSpecial(uri))
        {
            if (elemName.Prefix.Length != 0)
            {
                elemName = new FingerprintedQName("", uri, elemName.LocalPart);
            }
            ns2 = ns2.Put("", uri);
        }
        foreach (var att in attributes)
        {
            var name = att.NodeName;
            var attUri = name.NamespaceUri;
            if (IsSpecial(attUri))
            {
                ns2 = ns2.Put(name.Prefix, attUri);
            }
        }
        NextReceiver.StartElement(elemName, type, attributes, ns2, location, properties);
    }
}
