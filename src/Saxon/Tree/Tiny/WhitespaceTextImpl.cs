// Ported from net/sf/saxon/tree/tiny/WhitespaceTextImpl.java (Saxon-HE 13.1).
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

/// <summary>
/// A whitespace-only text node of a tiny tree whose text is stored compressed in the node's
/// "alpha" and "beta" (a <see cref="CompressedWhitespace"/> value) rather than in the text
/// buffer. (Java <c>WhitespaceTextImpl</c>.)
/// </summary>
internal sealed class WhitespaceTextImpl : TinyNodeImpl
{
    /// <summary>A compressed whitespace text node of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    public WhitespaceTextImpl(TinyTree tree, int nodeNr)
        : base(tree, nodeNr)
    {
    }

    /// <summary>The text.</summary>
    public override UnicodeString UnicodeStringValue => new CompressedWhitespace(GetLongValue(tree, nodeNr));

    /// <summary>The text of a compressed whitespace node, without making the node object.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    public static UnicodeString GetStringValue(TinyTree tree, int nodeNr) =>
        new CompressedWhitespace(GetLongValue(tree, nodeNr));

    /// <summary>Appends the text of a compressed whitespace node to a builder.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    /// <param name="buffer">The builder.</param>
    public static void AppendStringValue(TinyTree tree, int nodeNr, UnicodeBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        buffer.Append(CompressedWhitespace.Uncompress(GetLongValue(tree, nodeNr)));
    }

    /// <summary>The text, as xs:untypedAtomic.</summary>
    public override IAtomicSequence Atomize() => Sagain.Value.StringValue.MakeUntypedAtomic(UnicodeStringValue);

    /// <summary>The compressed value: "alpha" in the top 32 bits and "beta" below.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    public static long GetLongValue(TinyTree tree, int nodeNr)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }
        return ((long)tree.alpha[nodeNr] << 32) | (tree.beta[nodeNr] & 0xffffffffL);
    }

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
}
