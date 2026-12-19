// Ported from net/sf/saxon/expr/AxisAtomizingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Atomizes the nodes of an axis iterator that can deliver their atomized values directly
/// (saving the creation of node objects).
/// </summary>
internal sealed class AxisAtomizingIterator : ISequenceIterator
{
    private readonly IAtomizedValueIterator _base;
    private IAtomicSequence? _results;
    private int _atomicPosition;

    /// <summary>Creates the iterator.</summary>
    /// <param name="base">The axis iterator.</param>
    public AxisAtomizingIterator(IAtomizedValueIterator @base)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        while (true)
        {
            if (_results is not null)
            {
                if (_atomicPosition < _results.Length)
                {
                    return _results.ItemAt(_atomicPosition++);
                }
                _results = null;
                continue;
            }
            var atomized = _base.NextAtomizedValue();
            if (atomized is null)
            {
                _results = null;
                return null;
            }
            if (atomized is AtomicValue value)
            {
                _results = null;
                return value;
            }
            _results = atomized;
            _atomicPosition = 0;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _base.Dispose();
}
