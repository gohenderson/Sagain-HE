// Ported from net/sf/saxon/tree/iter/TwoItemIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>An iterator over a sequence of exactly two items. (Java <c>TwoItemIterator</c>.)</summary>
internal class TwoItemIterator : ILookaheadIterator, IGroundedIterator, ILastPositionFinder
{
    private readonly IItem _one;
    private readonly IItem _two;
    private int _pos;

    /// <summary>An iterator over two items.</summary>
    public TwoItemIterator(IItem one, IItem two)
    {
        _one = one ?? throw new ArgumentNullException(nameof(one));
        _two = two ?? throw new ArgumentNullException(nameof(two));
    }

    /// <summary>True.</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether both items haven't been read yet.</summary>
    public bool HasNext => _pos < 2;

    /// <summary>The first item, then the second, then null.</summary>
    public IItem? Next()
    {
        switch (_pos++)
        {
            case 0:
                return _one;
            case 1:
                return _two;
            default:
                return null;
        }
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>2.</summary>
    public int GetLength() => 2;

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;

    /// <summary>The items not yet read.</summary>
    public IGroundedValue GetResidue()
    {
        switch (_pos)
        {
            case 0:
                return new SequenceExtent<IItem>(new[] { _one, _two });
            case 1:
                return _two;
            default:
                return EmptySequence.Instance;
        }
    }

    /// <summary>All the items (the Java's default: the items read from here on).</summary>
    public IGroundedValue Materialize() => SequenceExtent.From(this).Reduce();

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
