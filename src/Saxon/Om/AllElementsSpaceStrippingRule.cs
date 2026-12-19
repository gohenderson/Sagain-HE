// Ported from net/sf/saxon/om/AllElementsSpaceStrippingRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>A rule that strips whitespace from all elements (<c>xsl:strip-space elements="*"</c>). (Java <c>AllElementsSpaceStrippingRule</c>.)</summary>
internal sealed class AllElementsSpaceStrippingRule : ISpaceStrippingRule
{
    private AllElementsSpaceStrippingRule()
    {
    }

    /// <summary>The single instance.</summary>
    public static AllElementsSpaceStrippingRule Instance { get; } = new();

    /// <summary>Always <see cref="Stripper.StripDefault"/>.</summary>
    public int IsSpacePreserving(INodeName nodeName, ISchemaType? schemaType) => Stripper.StripDefault;

    /// <summary>A stripper using this rule.</summary>
    public ProxyReceiver? MakeStripper(IReceiver nextReceiver) => new Stripper(this, nextReceiver);
}
