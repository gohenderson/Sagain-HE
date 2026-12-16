// Ported from net/sf/saxon/tree/iter/IncrementalIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator that steps from node to node with a function, such as from each node to its
/// parent, until the function gives null. The starting node itself isn't returned. (Java
/// <c>IncrementalIterator</c>.)
/// </summary>
internal class IncrementalIterator : ISequenceIterator
{
    private readonly Func<IGNode, IGNode?> _stepper;
    private IGNode? _nextItem;

    /// <summary>An iterator over the nodes <paramref name="stepper"/> reaches from <paramref name="start"/>.</summary>
    /// <param name="start">The starting node (not returned).</param>
    /// <param name="stepper">The step from one node to the next: null at the end.</param>
    public IncrementalIterator(IGNode start, Func<IGNode, IGNode?> stepper)
    {
        _stepper = stepper ?? throw new ArgumentNullException(nameof(stepper));
        _nextItem = stepper(start ?? throw new ArgumentNullException(nameof(start)));
    }

    /// <summary>The next node, or null at the end.</summary>
    public IItem? Next()
    {
        var current = _nextItem;
        if (current is not null)
        {
            _nextItem = _stepper(current);
        }
        return current;
    }

    /// <summary>Does nothing: there's nothing to close.</summary>
    public void Dispose() => GC.SuppressFinalize(this);
}
