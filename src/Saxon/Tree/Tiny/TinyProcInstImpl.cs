// Ported from net/sf/saxon/tree/tiny/TinyProcInstImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tree.Tiny;

/// <summary>
/// A processing instruction of a tiny tree: its target is its name, and its data is in the
/// tree's comment buffer. (Java <c>TinyProcInstImpl</c>.)
/// </summary>
internal sealed class TinyProcInstImpl : TinyNodeImpl
{
    public TinyProcInstImpl(TinyTree tree, int nodeNr)
        : base(tree, nodeNr)
    {
    }

    /// <summary>The data.</summary>
    public override UnicodeString UnicodeStringValue
    {
        get
        {
            var start = tree.alpha[nodeNr];
            var len = tree.beta[nodeNr];
            if (len == 0)
            {
                return EmptyUnicodeString.Instance; // need to special-case this for the Microsoft JVM
            }
            return tree.commentBuffer!.Substring(start, start + len);
        }
    }

    /// <summary>The data, as xs:string.</summary>
    public override IAtomicSequence Atomize() => new StringValue(UnicodeStringValue);

    /// <summary><see cref="SaxonType.ProcessingInstruction"/>.</summary>
    public override int NodeKind => SaxonType.ProcessingInstruction;

    /// <summary>The base URI, from <see cref="Navigator.GetBaseUri(INodeInfo)"/>.</summary>
    public override string? BaseUri => Navigator.GetBaseUri(this);

    /// <summary>Copies the processing instruction to a receiver.</summary>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        receiver.ProcessingInstruction(DisplayName, UnicodeStringValue, location, ReceiverOption.None);

    /// <summary>The target (Java <c>getTarget()</c>).</summary>
    public string Target => DisplayName;

    /// <summary>The data (Java <c>getData()</c>).</summary>
    public UnicodeString Data => UnicodeStringValue;
}
