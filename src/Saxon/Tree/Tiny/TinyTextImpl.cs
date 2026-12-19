// Ported from net/sf/saxon/tree/tiny/TinyTextImpl.java (Saxon-HE 13.1).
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

namespace Sagain.Tree.Tiny;

/// <summary>A text node of a tiny tree. (Java <c>TinyTextImpl</c>.)</summary>
internal sealed class TinyTextImpl : TinyNodeImpl
{
    /// <summary>A text node of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    public TinyTextImpl(TinyTree tree, int nodeNr)
        : base(tree, nodeNr)
    {
    }

    /// <summary>The text of a text node (or textual element), without making the node object.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    public static UnicodeString GetStringValue(TinyTree tree, int nodeNr)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }
        var start = tree.alpha[nodeNr];
        var len = tree.beta[nodeNr];
        return tree.textBuffer.Substring(start, start + len);
    }

    /// <summary>The text.</summary>
    public override UnicodeString UnicodeStringValue => GetStringValue(tree, nodeNr);

    /// <summary><see cref="SaxonType.Text"/>.</summary>
    public override int NodeKind => SaxonType.Text;

    /// <summary>Copies the text to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy.</param>
    /// <param name="location">The location to give the copy.</param>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.Characters(UnicodeStringValue, location, ReceiverOption.None);
    }

    /// <summary>The text, as xs:untypedAtomic.</summary>
    public override IAtomicSequence Atomize() => Sagain.Value.StringValue.MakeUntypedAtomic(UnicodeStringValue);
}
