// Ported from net/sf/saxon/tree/iter/AdjacentTextNodeMergingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator that merges adjacent text nodes from the sequence it reads into single text
/// nodes, and drops text nodes that are then empty.
/// </summary>
internal sealed class AdjacentTextNodeMergingIterator : ILookaheadIterator
{
    private readonly ISequenceIterator _base;
    private IItem? _next;

    /// <summary>Makes the iterator.</summary>
    /// <param name="base">The sequence to read.</param>
    public AdjacentTextNodeMergingIterator(ISequenceIterator @base)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
        _next = @base.Next();
    }

    /// <inheritdoc/>
    public bool HasNext => _next is not null;

    /// <inheritdoc/>
    public IItem? Next()
    {
        while (true)
        {
            var current = _next;
            if (current is null)
            {
                return null;
            }
            _next = _base.Next();

            if (!AdjacentTextNodeMerger.IsTextNode(current))
            {
                return current;
            }
            var ub = new UnicodeBuilder();
            ub.Append(current.UnicodeStringValue);
            while (AdjacentTextNodeMerger.IsTextNode(_next))
            {
                ub.Append(_next!.UnicodeStringValue);
                _next = _base.Next();
            }
            if (ub.IsEmpty)
            {
                continue;
            }
            var o = new Orphan(((INodeInfo)current).Configuration);
            o.SetNodeKind(SaxonType.Text);
            o.SetStringValue(ub.ToUnicodeString());
            return o;
        }
    }

    /// <inheritdoc/>
    public bool SupportsHasNext => true;

    /// <inheritdoc/>
    public void Dispose() => _base.Dispose();
}
