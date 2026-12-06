// Ported from net/sf/saxon/functions/Nilled_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The function <c>fn:nilled()</c> with one argument.</summary>
public class Nilled_1 : SystemFunction
{
    private static BooleanValue? GetNilledProperty(INodeInfo? node)
    {
        if (node is null || node.NodeKind != SaxonType.Element)
        {
            return null;
        }
        return BooleanValue.Get(node.IsNilled);
    }

    /// <summary>Whether a node is a nilled element.</summary>
    /// <param name="node">The node, or null.</param>
    public static bool IsNilled(INodeInfo? node)
    {
        var b = GetNilledProperty(node);
        return b is not null && b.BoolValue;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var node = (INodeInfo?)arguments[0].Head();
        if (node is null || node.NodeKind != SaxonType.Element)
        {
            return EmptySequence.Instance;
        }
        return BooleanValue.Get(IsNilled(node));
    }
}
