// Ported from net/sf/saxon/tree/iter/SingletonIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>An iterator over a sequence of exactly one item. (Java <c>SingletonIterator</c>.)</summary>
internal class SingletonIterator : IFocusIterator, IReversibleIterator, ILastPositionFinder,
    IGroundedIterator, ILookaheadIterator
{
    private readonly IItem _item;
    private int _currentPosition = -1;

    /// <summary>An iterator over one item.</summary>
    public SingletonIterator(IItem value)
    {
        _item = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// An iterator over the item, or over the empty sequence if it's null (an
    /// <see cref="EmptyIterator"/>).
    /// </summary>
    public static ISequenceIterator MakeIterator(IItem? item) =>
        item is null ? EmptyIterator.Instance : new SingletonIterator(item);

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether the item hasn't been read yet.</summary>
    public bool HasNext => _currentPosition < 0;

    /// <summary>The item the first time, then null.</summary>
    public IItem? Next() => ++_currentPosition == 0 ? _item : null;

    /// <summary>The item, once it has been read and until the end.</summary>
    public IItem? Current => _currentPosition == 0 ? _item : null;

    /// <summary>0 before the item is read, 1 once it has been, then 2 after the end.</summary>
    public int Position => _currentPosition + 1;

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>1.</summary>
    public int GetLength() => 1;

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;

    /// <summary>A new iterator over the same item.</summary>
    public SingletonIterator GetReverseIterator() => GetReverseIteratorCore();

    ISequenceIterator IReversibleIterator.GetReverseIterator() => GetReverseIteratorCore();

    /// <summary>A new iterator over the same item, of this iterator's class.</summary>
    protected virtual SingletonIterator GetReverseIteratorCore() => new(_item);

    /// <summary>The item (Java <c>getValue()</c>).</summary>
    public IItem Value => _item;

    /// <summary>The item.</summary>
    public IGroundedValue Materialize() => _item;

    /// <summary>The item if it hasn't been read yet, otherwise the empty sequence.</summary>
    public IGroundedValue GetResidue() => _currentPosition < 0 ? _item : EmptySequence.Instance;
}
