// Ported from net/sf/saxon/event/CommentStripper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// A filter that removes comments and processing instructions, joining the text on either
/// side of them, and can skip elements (XSLT 4.0's <c>xsl:note</c>). Used when reading
/// stylesheets. (Java <c>CommentStripper</c>.)
/// </summary>
internal class CommentStripper : ProxyReceiver
{
    private UnicodeString? _currentTextNode;
    private ILocation? _currentTextLocation;
    private int _depthOfHole;

    /// <summary>A stripper passing events on to a receiver.</summary>
    public CommentStripper(IReceiver next)
        : base(next)
    {
    }

    /// <summary>Which elements are skipped, with their content; none by default.</summary>
    public Func<INodeName, bool> SkippedElementTest { get; set; } = _ => false;

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (_depthOfHole == 0)
        {
            if (SkippedElementTest(elemName))
            {
                _depthOfHole++;
            }
            else
            {
                Flush();
                NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
            }
        }
        else
        {
            _depthOfHole++;
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        if (_depthOfHole > 0)
        {
            _depthOfHole--;
        }
        else
        {
            Flush();
            NextReceiver.EndElement();
        }
    }

    /// <summary>Holds text back, to be joined with any text after a comment or processing instruction.</summary>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (_depthOfHole == 0)
        {
            if (_currentTextNode is null)
            {
                _currentTextNode = chars;
                _currentTextLocation = location;
            }
            else
            {
                _currentTextNode = _currentTextNode.Concat(chars);
            }
        }
    }

    /// <summary>Removes the comment.</summary>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
    }

    /// <summary>Removes the processing instruction.</summary>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
    }

    private void Flush()
    {
        if (_currentTextNode is not null)
        {
            NextReceiver.Characters(_currentTextNode, _currentTextLocation!, ReceiverOption.None);
        }
        _currentTextNode = null;
        _currentTextLocation = null;
    }
}
