// Ported from net/sf/saxon/event/DocumentValidator.java (Saxon-HE 13.1).
// Copyright (c) 2004-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Event;

/// <summary>
/// A filter that checks a document is well formed: exactly one element at the top, and no text
/// outside it but whitespace, which it drops.
/// </summary>
internal class DocumentValidator : ProxyReceiver
{
    private readonly string _errorCode;
    private bool _foundElement;
    private int _level;

    /// <summary>Creates the filter.</summary>
    /// <param name="next">The receiver to pass events to.</param>
    /// <param name="errorCode">The error code for a document that isn't well formed.</param>
    public DocumentValidator(IReceiver next, string errorCode)
        : base(next) => _errorCode = errorCode;

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (_foundElement && _level == 0)
        {
            throw new XPathException("A valid document must have only one child element", _errorCode);
        }
        _foundElement = true;
        _level++;
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (_level == 0)
        {
            if (Whitespace.IsAllWhite(chars))
            {
                return; // whitespace outside the outermost element is dropped
            }
            throw new XPathException("A valid document must contain no text outside the outermost element (found \"" +
                                     Err.Truncate30(chars.Tidy()) + "\")", _errorCode);
        }
        NextReceiver.Characters(chars, location, properties);
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _level--;
        NextReceiver.EndElement();
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        if (_level == 0)
        {
            if (!_foundElement)
            {
                throw new XPathException("A valid document must have a child element", _errorCode);
            }
            _foundElement = false;
            NextReceiver.EndDocument();
            _level = -1;
        }
    }
}
