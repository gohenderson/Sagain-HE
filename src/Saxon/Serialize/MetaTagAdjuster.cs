// Ported from net/sf/saxon/serialize/MetaTagAdjuster.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>
/// Puts a <c>meta</c> element giving the content type (or, for HTML 5, the charset) first in
/// the <c>head</c> element, and drops any <c>meta</c> elements there that give one.
/// </summary>
internal class MetaTagAdjuster(IReceiver nextReceiver) : ProxyReceiver(nextReceiver)
{
    private bool _seekingHead = true;
    private int _droppingMetaTags = -1;
    private bool _inMetaTag;
    private string _encoding = "UTF-8";
    private string _mediaType = "text/html";
    private int _level;
    private bool _isXhtml;
    private int _htmlVersion = 4;

    /// <summary>Reads the encoding, media type and HTML version from the serialization parameters.</summary>
    /// <param name="details">The parameters.</param>
    public void SetOutputProperties(OutputProperties details)
    {
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        _encoding = details.GetProperty(OutputKeys.Encoding) ?? "UTF-8";
        _mediaType = details.GetProperty(OutputKeys.MediaType) ?? "text/html";
        var htmlVn = details.GetProperty(SaxonOutputKeys.HtmlVersion);
        if (htmlVn is null && !_isXhtml)
        {
            htmlVn = details.GetProperty(OutputKeys.Version);
        }
        if (htmlVn is not null && htmlVn.StartsWith("5", StringComparison.Ordinal))
        {
            _htmlVersion = 5;
        }
    }

    /// <summary>Sets whether the output is XHTML (names compared exactly, in the XHTML namespace) or HTML (ignoring case).</summary>
    /// <param name="xhtml">True for XHTML.</param>
    public void SetIsXhtml(bool xhtml) => _isXhtml = xhtml;

    private bool ComparesEqual(string name1, string name2) =>
        _isXhtml ? name1 == name2 : HtmlTagHashSet.JavaEqualsIgnoreCase(name1, name2);

    private bool MatchesName(INodeName name, string local)
    {
        if (_isXhtml)
        {
            if (name.LocalPart != local)
            {
                return false;
            }
            return _htmlVersion == 5
                ? name.HasUri(NamespaceUri.Null) || name.HasUri(NamespaceUri.Xhtml)
                : name.HasUri(NamespaceUri.Xhtml);
        }
        return HtmlTagHashSet.JavaEqualsIgnoreCase(name.LocalPart, local);
    }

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
        if (_droppingMetaTags == _level && MatchesName(elemName, "meta"))
        {
            var found = false;
            foreach (var att in attributes)
            {
                var name = att.NodeName.LocalPart;
                if (ComparesEqual(name, "http-equiv"))
                {
                    var value = Whitespace.Trim(StringView.Of(att.Value)).ToString();
                    if (HtmlTagHashSet.JavaEqualsIgnoreCase(value, "Content-Type"))
                    {
                        found = true;
                        break;
                    }
                }
                else if (ComparesEqual(name, "charset"))
                {
                    found = true;
                    break;
                }
            }
            _inMetaTag = found;
            if (found)
            {
                return;
            }
        }
        _level++;
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
        if (_seekingHead && MatchesName(elemName, "head"))
        {
            var metaCode = new FingerprintedQName(elemName.Prefix, elemName.NamespaceUri, "meta");
            IAttributeMap atts = EmptyAttributeMap.Instance;
            if (_htmlVersion == 5)
            {
                atts = atts.Put(new AttributeInfo(new NoNamespaceName("charset"),
                    BuiltInAtomicType.UntypedAtomic, _encoding, Loc.None, ReceiverOption.None));
            }
            else
            {
                atts = atts.Put(new AttributeInfo(new NoNamespaceName("http-equiv"),
                    BuiltInAtomicType.UntypedAtomic, "Content-Type", Loc.None, ReceiverOption.None));
                atts = atts.Put(new AttributeInfo(new NoNamespaceName("content"),
                    BuiltInAtomicType.UntypedAtomic, _mediaType + "; charset=" + _encoding, Loc.None, ReceiverOption.None));
            }
            NextReceiver.StartElement(metaCode, Untyped.Instance, atts, namespaces, location, ReceiverOption.None);
            _droppingMetaTags = _level;
            _seekingHead = false;
            NextReceiver.EndElement();
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        if (_inMetaTag)
        {
            _inMetaTag = false;
        }
        else
        {
            _level--;
            if (_droppingMetaTags == _level + 1)
            {
                _droppingMetaTags = -1;
            }
            NextReceiver.EndElement();
        }
    }
}
