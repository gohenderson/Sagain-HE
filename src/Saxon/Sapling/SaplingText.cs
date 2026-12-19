// Ported from net/sf/saxon/sapling/SaplingText.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Sapling;

/// <summary>A text node in a sapling tree. Like all sapling nodes, it is immutable.</summary>
internal class SaplingText : SaplingNode
{
    /// <summary>Creates a text node (usually done with <see cref="Saplings.Text"/>).</summary>
    /// <param name="value">The string value.</param>
    public SaplingText(string value)
    {
        StringValue = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <inheritdoc/>
    public override int NodeKind => SaxonType.Text;

    /// <summary>The string value of the node.</summary>
    public string StringValue { get; }

    /// <inheritdoc/>
    public override void Deliver(IReceiver receiver, ParseOptions? options)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.Characters(StringView.Of(StringValue), Loc.None, ReceiverOption.None);
    }
}
