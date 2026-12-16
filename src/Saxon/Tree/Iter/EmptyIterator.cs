// Ported from net/sf/saxon/tree/iter/EmptyIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>An iterator over the empty sequence. (Java <c>EmptyIterator</c>, an enum with one value.)</summary>
internal sealed class EmptyIterator : IReversibleIterator, ILastPositionFinder, IGroundedIterator,
    ILookaheadIterator, IAtomizedValueIterator
{
    private EmptyIterator()
    {
    }

    /// <summary>The one instance (Java <c>INSTANCE</c> and <c>getInstance()</c>).</summary>
    public static EmptyIterator Instance { get; } = new();

    /// <summary>Null: there are no items.</summary>
    public IAtomicSequence? NextAtomizedValue() => null;

    /// <summary>Null: there are no items.</summary>
    public IItem? Next() => null;

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>0.</summary>
    public int GetLength() => 0;

    /// <summary>This iterator.</summary>
    public ISequenceIterator GetReverseIterator() => this;

    /// <summary>The empty sequence.</summary>
    public IGroundedValue Materialize() => EmptySequence.Instance;

    /// <summary>The empty sequence.</summary>
    public IGroundedValue GetResidue() => EmptySequence.Instance;

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>False.</summary>
    public bool HasNext => false;

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;
}
