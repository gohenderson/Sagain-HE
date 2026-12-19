// Ported from net/sf/saxon/event/SequenceCollector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Event;

/// <summary>A receiver that collects the items it is given into a list.</summary>
/// <param name="pipe">The pipeline configuration.</param>
/// <param name="estimatedSize">The expected number of items.</param>
internal sealed class SequenceCollector(PipelineConfiguration pipe, int estimatedSize) : SequenceWriter(pipe)
{
    private List<IItem> _list = new(estimatedSize);

    /// <summary>Creates a collector expecting about 20 items.</summary>
    /// <param name="pipe">The pipeline configuration.</param>
    public SequenceCollector(PipelineConfiguration pipe)
        : this(pipe, 20)
    {
    }

    /// <summary>Forgets the items collected, so the collector can be used again.</summary>
    public void Reset() => _list = new List<IItem>(Math.Min(_list.Count + 10, 50));

    /// <inheritdoc/>
    public override void Write(IItem item) => _list.Add(item);

    /// <summary>The items collected, as a value.</summary>
    public IGroundedValue Sequence => _list.Count switch
    {
        0 => EmptySequence.Instance,
        1 => _list[0],
        _ => new SequenceExtent<IItem>(_list),
    };

    /// <summary>Iterates over the items collected.</summary>
    public ISequenceIterator Iterate() =>
        _list.Count == 0 ? EmptyIterator.Instance : new ListIterator<IItem>(_list);

    /// <summary>The items collected.</summary>
    public IList<IItem> List => _list;

    /// <summary>The first item collected, or null.</summary>
    public IItem? FirstItem => _list.Count == 0 ? null : _list[0];
}
