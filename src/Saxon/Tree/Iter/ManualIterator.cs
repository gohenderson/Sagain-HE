// Ported from net/sf/saxon/tree/iter/ManualIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Tree.Iter;

/// <summary>
/// A focus whose item and position are set by hand rather than by iterating: it stands for the
/// context item when there's no real sequence. <see cref="Next"/> always returns null. (Java
/// <c>ManualIterator</c>.)
/// </summary>
internal class ManualIterator : IFocusIterator, IReversibleIterator, ILastPositionFinder,
    IGroundedIterator, ILookaheadIterator
{
    private IItem? _item;
    private Func<int>? _lengthFinder;

    /// <summary>A focus with no item, at position 0.</summary>
    public ManualIterator()
    {
        _item = null;
        Position = 0;
    }

    /// <summary>A focus on an item at a position.</summary>
    public ManualIterator(IItem? value, int position)
    {
        _item = value;
        Position = position;
    }

    /// <summary>A focus on a single item: position 1 of 1.</summary>
    public ManualIterator(IItem? value)
    {
        _item = value;
        Position = 1;
        _lengthFinder = () => 1;
    }

    /// <summary>Sets the context item (Java <c>setContextItem</c>).</summary>
    public void SetContextItem(IItem? value) => _item = value;

    /// <summary>Sets how <see cref="GetLength"/> finds the length (Java <c>setLengthFinder</c>).</summary>
    public void SetLengthFinder(Func<int>? finder) => _lengthFinder = finder;

    /// <summary>Adds one to the position.</summary>
    public void IncrementPosition() => Position++;

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether the position isn't the last.</summary>
    /// <exception cref="XPathException">There's no way to find the length.</exception>
    public bool HasNext => Position != GetLength();

    /// <summary>Null, always.</summary>
    public IItem? Next() => null;

    /// <summary>The context item.</summary>
    public IItem? Current => _item;

    /// <summary>The context position (Java <c>position()</c> and <c>setPosition</c>).</summary>
    public int Position { get; set; }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>The context size, from the length finder.</summary>
    /// <exception cref="XPathException">There's no length finder (a streaming restriction in the Java).</exception>
    public int GetLength()
    {
        if (_lengthFinder is null)
        {
            throw new XPathException("Saxon streaming restriction: last() cannot be used when consuming a sequence of streamed nodes, even if the items being processed are grounded");
        }
        return _lengthFinder();
    }

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;

    /// <summary>A focus on the same item, at position 1 of 1.</summary>
    public ManualIterator GetReverseIterator() => new(_item);

    ISequenceIterator IReversibleIterator.GetReverseIterator() => GetReverseIterator();

    /// <summary>The context item.</summary>
    public IGroundedValue Materialize() => (IGroundedValue?)_item ?? Value.EmptySequence.Instance;

    /// <summary>The context item.</summary>
    public IGroundedValue GetResidue() => (IGroundedValue?)_item ?? Value.EmptySequence.Instance;

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
