// Ported from net/sf/saxon/tree/iter/AtomizingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator over the atomized values of another iterator's items: each item's typed value,
/// which may be several atomic values or none. (Java <c>AtomizingIterator</c>.)
/// </summary>
internal class AtomizingIterator : IAtomicIterator
{
    private readonly ISequenceIterator _base;
    private IAtomicSequence? _currentValue;
    private int _currentValuePosition = 1;
    private int _currentValueSize = 1;
    private RoleDiagnostic? _roleDiagnostic;

    /// <summary>An iterator over the atomized values of <paramref name="base"/>'s items.</summary>
    public AtomizingIterator(ISequenceIterator @base)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
    }

    /// <summary>
    /// What is being atomized, for error messages: when an item can't be atomized, the error's
    /// message says what was being atomized. (Java <c>setRoleDiagnostic</c>.)
    /// </summary>
    public void SetRoleDiagnostic(RoleDiagnostic role) => _roleDiagnostic = role;

    /// <summary>The next atomic value, or null at the end.</summary>
    /// <exception cref="Trans.XPathException">An item can't be atomized (a function item, say).</exception>
    public AtomicValue? Next()
    {
        while (true)
        {
            if (_currentValue is not null)
            {
                if (_currentValuePosition < _currentValueSize)
                {
                    return _currentValue.ItemAt(_currentValuePosition++);
                }
                _currentValue = null;
            }
            var nextSource = _base.Next();
            if (nextSource is null)
            {
                _currentValue = null;
                return null;
            }
            IAtomicSequence v;
            try
            {
                v = nextSource.Atomize();
            }
            catch (XPathException e) when (_roleDiagnostic is not null)
            {
                throw e.WithMessage(e.Message + ". Failed while atomizing the " + _roleDiagnostic.Message);
            }
            if (v is AtomicValue av)
            {
                return av;
            }
            _currentValue = v;
            _currentValuePosition = 0;
            _currentValueSize = v.Length;
        }
    }

    IItem? ISequenceIterator.Next() => Next();

    /// <summary>Closes the other iterator.</summary>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
