// Ported from net/sf/saxon/expr/instruct/AbstractBlockIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr.Instruct;

/// <summary>Iterates over the concatenation of a number of sequences, delivered one after another.</summary>
internal abstract class AbstractBlockIterator : ISequenceIterator
{
    private int _size;
    private int _currentOperand;
    private ISequenceIterator? _currentIter;

    /// <summary>Creates the iterator; call <see cref="Init"/> before use.</summary>
    protected AbstractBlockIterator()
    {
    }

    /// <summary>Creates the iterator over a number of sequences.</summary>
    /// <param name="size">The number of sequences.</param>
    protected AbstractBlockIterator(int size)
    {
        _size = size;
        _currentOperand = 0;
    }

    /// <summary>Sets the number of sequences, and starts at the first.</summary>
    /// <param name="size">The number of sequences.</param>
    public void Init(int size)
    {
        _size = size;
        _currentOperand = 0;
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_currentOperand < 0)
        {
            return null;
        }
        while (true)
        {
            _currentIter ??= GetNthChildIterator(_currentOperand++);
            var current = _currentIter.Next();
            if (current is not null)
            {
                return current;
            }
            _currentIter = null;
            if (_currentOperand >= _size)
            {
                _currentOperand = -1;
                return null;
            }
        }
    }

    /// <summary>An iterator over the nth sequence.</summary>
    /// <param name="n">The sequence's number, from 0.</param>
    public abstract ISequenceIterator GetNthChildIterator(int n);

    /// <inheritdoc/>
    public void Dispose()
    {
        _currentIter?.Dispose();
        _currentOperand = -1;
        GC.SuppressFinalize(this);
    }
}
