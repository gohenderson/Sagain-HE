// Ported from net/sf/saxon/value/EmptySequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;

namespace Sagain.Value;

/// <summary>The empty sequence. There's one instance.</summary>
/// <remarks>
/// A Java enum with one value; here a sealed class with <see cref="Instance"/>. Java
/// <c>asIterable()</c> is <see cref="SequenceTool.Items(IGroundedValue)"/>.
/// (Java override not needed: <c>containsNode</c>, which gives false, as
/// <see cref="GroundedValueDefaults.ContainsNode"/> does for an empty sequence.)
/// </remarks>
internal sealed class EmptySequence : IGroundedValue
{
    private EmptySequence()
    {
    }

    /// <summary>The one instance (Java <c>INSTANCE</c> and <c>getInstance()</c>).</summary>
    public static EmptySequence Instance { get; } = new();

    /// <summary>The zero-length string.</summary>
    public UnicodeString UnicodeStringValue => EmptyUnicodeString.Instance;

    /// <summary>The zero-length string.</summary>
    public string StringValue => string.Empty;

    /// <summary>Null: there is no first item.</summary>
    public IItem? Head() => null;

    /// <summary>0.</summary>
    public int Length => 0;

    /// <summary>False.</summary>
    public bool EffectiveBooleanValue() => false;

    /// <summary>Null: there are no items.</summary>
    public IItem? ItemAt(int n) => null;

    /// <summary>The empty sequence.</summary>
    public IGroundedValue Subsequence(int start, int length) => this;

    /// <summary>"()".</summary>
    public override string ToString() => "()";

    /// <summary>The empty sequence.</summary>
    public IGroundedValue Reduce() => this;

    /// <summary>"()".</summary>
    public string ToShortString() => "()";

    /// <summary>An iterator over no items (<see cref="EmptyIterator"/>).</summary>
    public ISequenceIterator Iterate() => EmptyIterator.Instance;

    /// <summary>The empty sequence.</summary>
    public IGroundedValue Materialize() => this;

    /// <summary>The empty sequence.</summary>
    public ISequence MakeRepeatable() => this;

    /// <summary>
    /// The others concatenated: the empty sequence if there are none, the other itself if
    /// there's one.
    /// </summary>
    public IGroundedValue Concatenate(params IGroundedValue[] others)
    {
        if (others is null)
        {
            throw new ArgumentNullException(nameof(others));
        }
        if (others.Length == 0)
        {
            return this;
        }
        if (others.Length == 1)
        {
            return others[0];
        }
        var chain = new ZenoChain<IItem>();
        foreach (var val in others)
        {
            chain = chain.AddAll(val.Items());
        }
        return new ZenoSequence(chain);
    }
}
