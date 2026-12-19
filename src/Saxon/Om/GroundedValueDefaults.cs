// Ported from net/sf/saxon/om/GroundedValue.java (its default methods) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Ma.Zeno;
using Sagain.Trans;

namespace Sagain.Om;

/// <summary>
/// The Java's default methods of <c>GroundedValue</c>, for classes that implement
/// <see cref="IGroundedValue"/> and have no better way. (.NET Framework has no default interface
/// methods.)
/// </summary>
internal static class GroundedValueDefaults
{
    /// <summary>The effective boolean value, read from <see cref="ISequence.Iterate"/>.</summary>
    /// <exception cref="XPathException">The sequence has no effective boolean value (FORG0006).</exception>
    public static bool EffectiveBooleanValue(IGroundedValue value) =>
        ExpressionTool.EffectiveBooleanValue((value ?? throw new ArgumentNullException(nameof(value))).Iterate());

    /// <summary>
    /// Whether a node is one of a grounded value's items: an extension method, so any grounded
    /// value has it, as the Java's default method gives it to every <c>GroundedValue</c>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="sought">The node.</param>
    public static bool ContainsNode(this IGroundedValue value, INodeInfo sought) =>
        Expr.SingletonIntersectExpression.ContainsNode(
            (value ?? throw new ArgumentNullException(nameof(value))).Iterate(), sought);

    /// <summary>A short description of the value, for diagnostics: <see cref="Err.DepictSequence"/>.</summary>
    public static string ToShortString(IGroundedValue value) => Err.DepictSequence(value);

    /// <summary>The value followed by the others, in order, as a <see cref="ZenoSequence"/>.</summary>
    public static IGroundedValue Concatenate(IGroundedValue value, params IGroundedValue[] others)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (others is null)
        {
            throw new ArgumentNullException(nameof(others));
        }
        var chain = new ZenoChain<IItem>();
        chain = chain.AddAll(value.Items());
        foreach (var val in others)
        {
            chain = chain.AddAll(val.Items());
        }
        return new ZenoSequence(chain);
    }
}
