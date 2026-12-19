// Ported from net/sf/saxon/tree/linked/ProcInstImpl.java (Saxon-HE 13.1).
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

/// <summary>
/// A processing instruction of the linked tree, with its own location. (Java <c>ProcInstImpl</c>.)
/// </summary>
internal class ProcInstImpl : NodeImpl
{
    private UnicodeString _content;
    private string _name;
    private string? _systemId;
    private int _lineNumber = -1;
    private int _columnNumber = -1;

    /// <summary>A processing instruction.</summary>
    /// <param name="name">Its target (name).</param>
    /// <param name="content">Its data.</param>
    public ProcInstImpl(string name, UnicodeString content)
    {
        _name = name ?? throw new ArgumentNullException(nameof(name));
        _content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>The target, as a name in no namespace.</summary>
    public override INodeName? NodeName => new NoNamespaceName(_name);

    /// <summary>The data.</summary>
    public override UnicodeString UnicodeStringValue => _content;

    /// <summary>The typed value: the data as an xs:string.</summary>
    public override IAtomicSequence Atomize() => new StringValue(UnicodeStringValue);

    /// <summary><see cref="SaxonType.ProcessingInstruction"/>.</summary>
    public sealed override int NodeKind => SaxonType.ProcessingInstruction;

    /// <summary>Records where the processing instruction is in its source.</summary>
    /// <param name="uri">The system identifier.</param>
    /// <param name="lineNumber">The line number.</param>
    /// <param name="columnNumber">The column number.</param>
    public void SetLocation(string? uri, int lineNumber, int columnNumber)
    {
        _systemId = uri;
        _lineNumber = lineNumber;
        _columnNumber = columnNumber;
    }

    /// <summary>The system identifier recorded for the processing instruction; setting it sets the parent's.</summary>
    public override string? SystemId
    {
        get => _systemId;
        set => base.SystemId = value;
    }

    /// <summary>The line number recorded for the processing instruction, or -1.</summary>
    public override int LineNumber => _lineNumber;

    /// <summary>The column number recorded for the processing instruction, or -1.</summary>
    public override int ColumnNumber => _columnNumber;

    /// <summary>Copies the processing instruction to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">Not used.</param>
    /// <param name="location">The location to give the copy.</param>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.ProcessingInstruction(LocalPart, _content, location, ReceiverOption.None);
    }

    /// <summary>Renames the processing instruction (its local name is taken).</summary>
    /// <param name="newName">The new name.</param>
    /// <param name="inherit">Not used.</param>
    public override void Rename(INodeName newName, bool inherit) =>
        _name = (newName ?? throw new ArgumentNullException(nameof(newName))).LocalPart;

    /// <summary>Replaces the data.</summary>
    /// <param name="stringValue">The new data.</param>
    public override void ReplaceStringValue(UnicodeString stringValue) =>
        _content = stringValue ?? throw new ArgumentNullException(nameof(stringValue));
}
