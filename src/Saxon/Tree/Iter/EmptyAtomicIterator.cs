// Ported from net/sf/saxon/tree/iter/EmptyAtomicIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>
/// An atomic iterator over the empty sequence. (Java <c>EmptyAtomicIterator</c>, an enum with
/// one value.)
/// </summary>
internal sealed class EmptyAtomicIterator : IAtomicIterator, IReversibleIterator, ILastPositionFinder,
    IGroundedIterator, ILookaheadIterator
{
    private EmptyAtomicIterator()
    {
    }

    /// <summary>The one instance (Java <c>INSTANCE</c> and <c>getInstance()</c>).</summary>
    public static EmptyAtomicIterator Instance { get; } = new();

    /// <summary>Null: there are no values.</summary>
    public AtomicValue? Next() => null;

    IItem? ISequenceIterator.Next() => null;

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>0.</summary>
    public int GetLength() => 0;

    /// <summary>This iterator.</summary>
    public ISequenceIterator GetReverseIterator() => this;

    /// <summary>An empty <see cref="AtomicArray"/>.</summary>
    public IGroundedValue Materialize() => AtomicArray.EmptyAtomicArray;

    /// <summary>An empty <see cref="AtomicArray"/>.</summary>
    public IGroundedValue GetResidue() => AtomicArray.EmptyAtomicArray;

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>False.</summary>
    public bool HasNext => false;

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }
}
