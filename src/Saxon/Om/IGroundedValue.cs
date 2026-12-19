// Ported from net/sf/saxon/om/GroundedValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;

namespace Sagain.Om;

/// <summary>
/// A sequence that is fully evaluated and held in memory, so its items can be read by
/// position. (Java <c>GroundedValue</c>.)
/// </summary>
/// <remarks>
/// .NET Framework has no default interface methods, so the Java's default methods are
/// implemented by each class, with the help of <see cref="GroundedValueDefaults"/>. Java
/// <c>asIterable()</c> and <c>containsNode()</c> are the extension methods
/// <see cref="SequenceTool.Items(IGroundedValue)"/> and <see cref="GroundedValueDefaults.ContainsNode"/>.
/// </remarks>
internal interface IGroundedValue : ISequence
{
    /// <summary>The item at a position counted from 0, or null if there is none.</summary>
    IItem? ItemAt(int n);

    /// <summary>
    /// The items from <paramref name="start"/> (counted from 0) for <paramref name="length"/>
    /// items, or as many as there are.
    /// </summary>
    IGroundedValue Subsequence(int start, int length);

    /// <summary>The number of items.</summary>
    int Length { get; }

    /// <summary>The effective boolean value of the sequence.</summary>
    /// <exception cref="Trans.XPathException">The sequence has no effective boolean value (FORG0006).</exception>
    bool EffectiveBooleanValue();

    /// <summary>The string value of the sequence (Java <c>getUnicodeStringValue()</c>).</summary>
    /// <exception cref="Trans.XPathException">The sequence has no string value (a function item, say).</exception>
    UnicodeString UnicodeStringValue { get; }

    /// <summary>The string value of the sequence as a .NET string (Java <c>getStringValue()</c>).</summary>
    /// <exception cref="Trans.XPathException">The sequence has no string value (a function item, say).</exception>
    string StringValue { get; }

    /// <summary>The simplest implementation of this value (an item for a one-item sequence, say).</summary>
    IGroundedValue Reduce();

    /// <summary>A short description of the value, for diagnostics.</summary>
    string ToShortString();

    /// <summary>
    /// This sequence followed by the others, in order, as a new sequence; none of them
    /// changes.
    /// </summary>
    IGroundedValue Concatenate(params IGroundedValue[] others);
}
