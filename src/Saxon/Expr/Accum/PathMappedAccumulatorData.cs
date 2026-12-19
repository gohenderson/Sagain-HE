// Ported from net/sf/saxon/expr/accum/PathMappedAccumulatorData.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Tiny;
using Sagain.Tree.Util;
using Sagain.Type.GNode;

namespace Sagain.Expr.Accum;

/// <summary>
/// The values of an accumulator for a tree copied from part of another (one whose
/// <see cref="TinyTree.CopiedFrom"/> is set): those of the corresponding original nodes.
/// </summary>
internal class PathMappedAccumulatorData : IAccumulatorData
{
    private readonly IAccumulatorData _originalData;
    private readonly INodeInfo _origin;

    internal PathMappedAccumulatorData(IAccumulatorData original, INodeInfo origin)
    {
        _originalData = original;
        _origin = origin;
    }

    /// <inheritdoc/>
    public Accumulator? Accumulator => null;

    /// <inheritdoc/>
    public ISequence GetValue(INodeInfo node, bool postDescent) => _originalData.GetValue(Map(node), postDescent);

    private INodeInfo Map(INodeInfo node)
    {
        if (_origin is TinyNodeImpl originNode && node is TinyNodeImpl tinyNode)
        {
            var nodeNrInSubtree = tinyNode.NodeNumber;
            return originNode.Tree.GetNode(nodeNrInSubtree + originNode.NodeNumber);
        }
        var path = new Stack<int>();
        INodeInfo? ancestor = node;
        while (ancestor is not null)
        {
            path.Push(Navigator.GetSiblingPosition(ancestor, AnyXNodeType.Instance, int.MaxValue));
            ancestor = (INodeInfo?)ancestor.Parent;
        }
        var target = _origin;
        while (path.Count > 0)
        {
            var pos = path.Pop();
            var kids = target.IterateChildAxis(AnyGNode.Instance);
            while (pos-- > 0)
            {
                target = (INodeInfo)kids.Next()!;
            }
        }
        return target;
    }
}
