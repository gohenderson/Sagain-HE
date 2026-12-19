// Ported from net/sf/saxon/om/NoElementsSpaceStrippingRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>A rule that strips whitespace from no elements. (Java <c>NoElementsSpaceStrippingRule</c>.)</summary>
internal sealed class NoElementsSpaceStrippingRule : ISpaceStrippingRule
{
    private NoElementsSpaceStrippingRule()
    {
    }

    /// <summary>The single instance.</summary>
    public static NoElementsSpaceStrippingRule Instance { get; } = new();

    /// <summary>Always <see cref="Stripper.AlwaysPreserve"/>.</summary>
    public int IsSpacePreserving(INodeName nodeName, ISchemaType? schemaType) => Stripper.AlwaysPreserve;

    /// <summary>Null: nothing is stripped.</summary>
    public ProxyReceiver? MakeStripper(IReceiver nextReceiver) => null;
}
