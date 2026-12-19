// Ported from net/sf/saxon/value/LazyString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;

namespace Sagain.Value;

/// <summary>
/// A string whose value is computed only when it's first needed, such as the stack trace in
/// <c>$err:stack-trace</c>. The value is computed at most once.
/// </summary>
internal class LazyString : IGroundedValue
{
    private readonly Func<string> _supplier;
    private readonly object _sync = new();
    private StringValue? _value;

    /// <summary>A string computed by a function when it's first needed.</summary>
    public LazyString(Func<string> supplier)
    {
        _supplier = supplier ?? throw new ArgumentNullException(nameof(supplier));
    }

    private StringValue Build()
    {
        lock (_sync)
        {
            return _value ??= new StringValue(_supplier());
        }
    }

    /// <inheritdoc/>
    public ISequenceIterator Iterate() => SingletonIterator.MakeIterator(Build());

    /// <inheritdoc/>
    public IItem? ItemAt(int n) => n == 0 ? Build() : null;

    /// <inheritdoc/>
    public IItem? Head() => Build();

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length) =>
        start <= 0 && start + length > 0 ? Build() : EmptySequence.Instance;

    /// <inheritdoc/>
    public int Length => 1;

    /// <inheritdoc/>
    public UnicodeString UnicodeStringValue => Build().UnicodeStringValue;

    /// <inheritdoc/>
    public string StringValue => Build().StringValue;

    /// <inheritdoc/>
    public bool EffectiveBooleanValue() => GroundedValueDefaults.EffectiveBooleanValue(this);

    /// <inheritdoc/>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public string ToShortString() => GroundedValueDefaults.ToShortString(this);

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);

    /// <inheritdoc/>
    public IGroundedValue Materialize() => this;

    /// <inheritdoc/>
    public ISequence MakeRepeatable() => this;
}
