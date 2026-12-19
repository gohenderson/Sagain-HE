// Ported from net/sf/saxon/expr/ValueTailIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>Iterates over a grounded value from a given position to the end.</summary>
internal class ValueTailIterator : IGroundedIterator, ILookaheadIterator
{
    private readonly IGroundedValue _baseValue;
    private readonly int _start; // zero-based
    private int _pos;

    /// <summary>Creates the iterator.</summary>
    /// <param name="base">The value.</param>
    /// <param name="start">The zero-based position of the first item delivered.</param>
    public ValueTailIterator(IGroundedValue @base, int start)
    {
        _baseValue = @base ?? throw new ArgumentNullException(nameof(@base));
        _start = start;
    }

    /// <inheritdoc/>
    public IItem? Next() => _baseValue.ItemAt(_start + _pos++);

    /// <inheritdoc/>
    public bool SupportsHasNext => true;

    /// <inheritdoc/>
    public bool HasNext => _baseValue.ItemAt(_start + _pos) is not null;

    /// <inheritdoc/>
    public bool IsActuallyGrounded => true;

    /// <inheritdoc/>
    public IGroundedValue Materialize() => _start == 0 ? _baseValue : _baseValue.Subsequence(_start, int.MaxValue);

    /// <inheritdoc/>
    public IGroundedValue GetResidue() =>
        _start == 0 && _pos == 0 ? _baseValue : _baseValue.Subsequence(_start + _pos, int.MaxValue);

    /// <inheritdoc/>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
