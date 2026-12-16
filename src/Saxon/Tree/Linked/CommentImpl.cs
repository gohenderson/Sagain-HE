// Ported from net/sf/saxon/tree/linked/CommentImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tree.Linked;

/// <summary>A comment of the linked tree, with its own location. (Java <c>CommentImpl</c>.)</summary>
internal class CommentImpl : NodeImpl
{
    private UnicodeString _comment;
    private string? _systemId;
    private int _lineNumber = -1;
    private int _columnNumber = -1;

    /// <summary>A comment with the given content.</summary>
    /// <param name="content">The comment's text.</param>
    public CommentImpl(UnicodeString content)
    {
        _comment = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>The comment's text.</summary>
    public sealed override UnicodeString UnicodeStringValue => _comment;

    /// <summary>The typed value: the text as an xs:string.</summary>
    public override IAtomicSequence Atomize() => new StringValue(UnicodeStringValue);

    /// <summary><see cref="SaxonType.Comment"/>.</summary>
    public sealed override int NodeKind => SaxonType.Comment;

    /// <summary>Copies the comment to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">Not used.</param>
    /// <param name="location">The location to give the copy.</param>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.Comment(_comment, location, ReceiverOption.None);
    }

    /// <summary>Replaces the comment's text.</summary>
    /// <param name="stringValue">The new text.</param>
    public override void ReplaceStringValue(UnicodeString stringValue) =>
        _comment = stringValue ?? throw new ArgumentNullException(nameof(stringValue));

    /// <summary>Records where the comment is in its source.</summary>
    /// <param name="uri">The system identifier.</param>
    /// <param name="lineNumber">The line number.</param>
    /// <param name="columnNumber">The column number.</param>
    public void SetLocation(string? uri, int lineNumber, int columnNumber)
    {
        _systemId = uri;
        _lineNumber = lineNumber;
        _columnNumber = columnNumber;
    }

    /// <summary>The system identifier recorded for the comment; setting it sets the parent's.</summary>
    public override string? SystemId
    {
        get => _systemId;
        set => base.SystemId = value;
    }

    /// <summary>The line number recorded for the comment, or -1.</summary>
    public override int LineNumber => _lineNumber;

    /// <summary>The column number recorded for the comment, or -1.</summary>
    public override int ColumnNumber => _columnNumber;
}
