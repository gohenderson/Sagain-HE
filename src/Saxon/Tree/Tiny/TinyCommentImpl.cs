// Ported from net/sf/saxon/tree/tiny/TinyCommentImpl.java (Saxon-HE 13.1).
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

/// <summary>A comment node of a tiny tree. (Java <c>TinyCommentImpl</c>.)</summary>
internal sealed class TinyCommentImpl : TinyNodeImpl
{
    public TinyCommentImpl(TinyTree tree, int nodeNr)
        : base(tree, nodeNr)
    {
    }

    /// <summary>The comment's text.</summary>
    public override UnicodeString UnicodeStringValue
    {
        get
        {
            var start = tree.alpha[nodeNr];
            var len = tree.beta[nodeNr];
            if (len == 0)
            {
                return EmptyUnicodeString.Instance;
            }
            return tree.commentBuffer!.Substring(start, start + len);
        }
    }

    /// <summary>The comment's text, as xs:string.</summary>
    public override IAtomicSequence Atomize() => new StringValue(UnicodeStringValue);

    /// <summary><see cref="SaxonType.Comment"/>.</summary>
    public override int NodeKind => SaxonType.Comment;

    /// <summary>Copies the comment to a receiver.</summary>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        receiver.Comment(UnicodeStringValue, location, ReceiverOption.None);
}
