// Ported from net/sf/saxon/event/IDFilter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// A filter that passes on only the element with a given ID (an <c>xml:id</c> attribute or an
/// attribute of type ID) and its content: a document's fragment identifier, when it is read
/// as events.
/// </summary>
/// <param name="next">The receiver of the element's events.</param>
/// <param name="id">The ID.</param>
internal class IDFilter(IReceiver next, string id) : ProxyReceiver(next)
{
    private readonly string _requiredId = id;
    private int _activeDepth;
    private bool _foundInDocument;

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        var matched = false;
        if (_activeDepth == 0)
        {
            foreach (var att in attributes)
            {
                if (att.NodeName.Equals(StandardNames.XmlIdName) ||
                    ReceiverOption.Contains(att.Properties, ReceiverOption.IsId))
                {
                    if (att.Value == _requiredId)
                    {
                        matched = true;
                        _foundInDocument = true;
                    }
                }
            }
            if (matched)
            {
                _activeDepth = 1;
                base.StartElement(elemName, type, attributes, namespaces, location, properties);
            }
        }
        else
        {
            _activeDepth++;
            base.StartElement(elemName, type, attributes, namespaces, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        if (_activeDepth > 0)
        {
            NextReceiver.EndElement();
            _activeDepth--;
        }
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        if (!_foundInDocument)
        {
            throw new XPathException("ID not found: " + _requiredId, "SXXP0003");
        }
        NextReceiver.EndDocument();
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (_activeDepth > 0)
        {
            base.Characters(chars, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (_activeDepth > 0)
        {
            base.ProcessingInstruction(name, data, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (_activeDepth > 0)
        {
            base.Comment(content, location, properties);
        }
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => true;
}
