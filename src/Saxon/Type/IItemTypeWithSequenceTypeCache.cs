// Ported from net/sf/saxon/type/ItemTypeWithSequenceTypeCache.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// An item type that keeps the four sequence types made from it with the common occurrence
/// indicators, so they aren't made again each time. (Java <c>ItemTypeWithSequenceTypeCache</c>.)
/// </summary>
internal interface IItemTypeWithSequenceTypeCache : IItemType
{
    /// <summary>The sequence type of exactly one item of this type.</summary>
    SequenceType One();

    /// <summary>The sequence type of zero or one item of this type (<c>?</c>).</summary>
    SequenceType ZeroOrOne();

    /// <summary>The sequence type of one or more items of this type (<c>+</c>).</summary>
    SequenceType OneOrMore();

    /// <summary>The sequence type of zero or more items of this type (<c>*</c>).</summary>
    SequenceType ZeroOrMore();
}

/// <summary>
/// The cache of the four sequence types for an <see cref="IItemTypeWithSequenceTypeCache"/>
/// (new in the port: the Java writes the four fields out in each class).
/// </summary>
internal sealed class SequenceTypeCache(IItemType type)
{
    private SequenceType? _one;
    private SequenceType? _zeroOrOne;
    private SequenceType? _oneOrMore;
    private SequenceType? _zeroOrMore;

    public SequenceType One => _one ??= new SequenceType(type, Expr.StaticProperty.ExactlyOne);

    public SequenceType ZeroOrOne => _zeroOrOne ??= new SequenceType(type, Expr.StaticProperty.AllowsZeroOrOne);

    public SequenceType OneOrMore => _oneOrMore ??= new SequenceType(type, Expr.StaticProperty.AllowsOneOrMore);

    public SequenceType ZeroOrMore => _zeroOrMore ??= new SequenceType(type, Expr.StaticProperty.AllowsZeroOrMore);
}
