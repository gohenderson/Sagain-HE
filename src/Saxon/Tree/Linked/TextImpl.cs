// Ported from net/sf/saxon/tree/linked/TextImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Tree.Linked;

/// <summary>
/// A text node of the linked tree. Its line and column, if kept, are held as an offset from
/// its parent's line. (Java <c>TextImpl</c>.)
/// </summary>
internal class TextImpl : NodeImpl
{
    private UnicodeString _content;
    private int _locationDelta = -1;

    /// <summary>A text node with the given content.</summary>
    /// <param name="content">The text.</param>
    public TextImpl(UnicodeString content)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>Appends text to the node.</summary>
    /// <param name="content">The text to add.</param>
    public void AppendStringValue(UnicodeString content) => _content = _content.Concat(content);

    /// <summary>The text.</summary>
    public override UnicodeString UnicodeStringValue => _content;

    /// <summary><see cref="SaxonType.Text"/>.</summary>
    public sealed override int NodeKind => SaxonType.Text;

    /// <summary>Copies the text to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">Not used.</param>
    /// <param name="location">The location to give the copy.</param>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.Characters(_content, location, ReceiverOption.None);
    }

    /// <summary>Replaces the text; an empty value deletes the node.</summary>
    /// <param name="stringValue">The new text.</param>
    public override void ReplaceStringValue(UnicodeString stringValue)
    {
        if (stringValue is null)
        {
            throw new ArgumentNullException(nameof(stringValue));
        }
        if (stringValue.IsEmpty)
        {
            Delete();
        }
        else
        {
            _content = stringValue;
        }
    }

    /// <summary>The line number, or -1 if it isn't known.</summary>
    public override int LineNumber
    {
        get
        {
            if (_locationDelta == -1)
            {
                return -1;
            }
            var parent = Parent;
            if (parent is null)
            {
                return -1;
            }
            var lineOffset = (_locationDelta >> 16) & 0xffff;
            var parentLine = parent.LineNumber;
            if (parentLine == -1)
            {
                return -1;
            }
            return parentLine + lineOffset;
        }
    }

    /// <summary>The column number, or -1 if it isn't known.</summary>
    public override int ColumnNumber => _locationDelta == -1 ? -1 : _locationDelta & 0xffff;

    /// <summary>
    /// Records the node's location, as an offset from its parent's line; nothing is kept if
    /// it is too far away, or the parent's line isn't known.
    /// </summary>
    /// <param name="loc">The location.</param>
    public void SetLocation(ILocation loc)
    {
        if (loc is null)
        {
            throw new ArgumentNullException(nameof(loc));
        }
        var parent = Parent;
        if (parent is null)
        {
            return;
        }
        var line = loc.LineNumber;
        var parentLine = parent.LineNumber;
        if (line == -1 || parentLine == -1)
        {
            return;
        }
        var lineDelta = line - parentLine;
        if (lineDelta >= 65535)
        {
            return;
        }
        var col = loc.ColumnNumber;
        if (col < 0 || col > 65535)
        {
            return;
        }
        _locationDelta = lineDelta << 16 | col;
    }
}
