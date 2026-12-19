// Ported from net/sf/saxon/tree/iter/SingleAtomicIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>An iterator over a single atomic value. (Java <c>SingleAtomicIterator</c>.)</summary>
internal class SingleAtomicIterator : SingletonIterator, IAtomicIterator
{
    /// <summary>An iterator over one atomic value.</summary>
    protected SingleAtomicIterator(AtomicValue value)
        : base(value)
    {
    }

    /// <summary>An iterator over one atomic value.</summary>
    public static IAtomicIterator MakeIterator(AtomicValue item) =>
        new SingleAtomicIterator(item ?? throw new ArgumentNullException(nameof(item)));

    /// <summary>A new iterator over the same value.</summary>
    public new SingleAtomicIterator GetReverseIterator() => (SingleAtomicIterator)GetReverseIteratorCore();

    /// <inheritdoc/>
    protected override SingletonIterator GetReverseIteratorCore() => new SingleAtomicIterator((AtomicValue)Value);

    /// <summary>The value the first time, then null.</summary>
    public new AtomicValue? Next() => (AtomicValue?)base.Next();
}
