// Ported from net/sf/saxon/expr/sort/GlobalOrderComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr.Sort;

/// <summary>
/// Compares nodes that may be in different trees: by document order within a tree, otherwise by
/// the trees' document numbers.
/// </summary>
/// <remarks>JNodes aren't ported, so the JNode branch is left out; XML nodes still sort before any other node.</remarks>
internal sealed class GlobalOrderComparer : IComparer<IGNode>
{
    private GlobalOrderComparer()
    {
    }

    /// <summary>The single instance.</summary>
    public static GlobalOrderComparer Instance { get; } = new();

    /// <inheritdoc/>
    public int Compare(IGNode? x, IGNode? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }
        if (x is INodeInfo x1 && y is INodeInfo x2)
        {
            var d1 = x1.TreeInfo.DocumentNumber;
            var d2 = x2.TreeInfo.DocumentNumber;
            if (d1 == d2)
            {
                return x1.CompareOrder(x2);
            }
            return Math.Sign(d1 - d2);
        }
        return x is INodeInfo ? -1 : +1;
    }
}
