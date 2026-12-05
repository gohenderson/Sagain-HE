// Ported from net/sf/saxon/value/EmptySequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Str;

namespace Saxon.Value;

/// <summary>The empty sequence. There's one instance.</summary>
/// <remarks>
/// A Java enum with one value; here a sealed class with <see cref="Instance"/>. Not yet
/// ported: <c>iterate()</c>, <c>asIterable()</c>, <c>containsNode</c> and
/// <c>concatenate</c>, which need <c>om</c>, <c>tree</c> and <c>ma</c>.
/// </remarks>
public sealed class EmptySequence : IGroundedValue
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
}
