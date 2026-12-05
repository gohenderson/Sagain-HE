// Ported from net/sf/saxon/om/LazySequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// A sequence over an iterator, which can be read only once: it's for passing a lazily
/// evaluated sequence to code that reads it once at most. (Java <c>LazySequence</c>.)
/// </summary>
public class LazySequence : ISequence
{
    private readonly ISequenceIterator _iterator;
    private readonly object _lock = new();
    private bool _used;

    /// <summary>A sequence over an iterator, which must be at its start.</summary>
    public LazySequence(ISequenceIterator iterator)
    {
        _iterator = iterator ?? throw new ArgumentNullException(nameof(iterator));
    }

    /// <summary>The first item, or null. This uses up the sequence.</summary>
    /// <exception cref="Trans.XPathException">Evaluating the first item failed.</exception>
    /// <exception cref="InvalidOperationException">The sequence has been read already.</exception>
    public IItem? Head() => Iterate().Next();

    /// <summary>The iterator. This uses up the sequence.</summary>
    /// <exception cref="InvalidOperationException">The sequence has been read already.</exception>
    public ISequenceIterator Iterate()
    {
        lock (_lock)
        {
            if (_used)
            {
                throw new InvalidOperationException("A LazySequence can only be read once");
            }
            _used = true;
            return _iterator;
        }
    }

    /// <summary>The items, read now and held in memory. This uses up the sequence.</summary>
    /// <exception cref="Trans.XPathException">Evaluating the sequence failed.</exception>
    /// <exception cref="InvalidOperationException">The sequence has been read already.</exception>
    public IGroundedValue Materialize() => SequenceTool.ToGroundedValue(Iterate());

    /// <summary>The items, read now and held in memory (<see cref="Materialize"/>).</summary>
    /// <exception cref="Trans.XPathException">Evaluating the sequence failed.</exception>
    /// <exception cref="InvalidOperationException">The sequence has been read already.</exception>
    public ISequence MakeRepeatable() => Materialize();
}
