// Ported from net/sf/saxon/s9api/streams/AxisStep.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api.Streams;

/// <summary>A step along an XPath axis: the nodes on the axis from a node, or none from another item.</summary>
internal sealed class AxisStep : Step<XdmNode>
{
    private readonly XdmAxis _axis;

    public AxisStep(XdmAxis axis) => _axis = axis;

    public override IEnumerable<XdmNode> Apply(XdmItem node)
    {
        if (node is not XdmNode n)
        {
            yield break;
        }
        using var iter = n.EnumerateAxis(_axis);
        while (iter.MoveNext())
        {
            yield return iter.Current;
        }
    }
}
