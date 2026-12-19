// Ported from net/sf/saxon/om/Item.java (its default methods) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>
/// The Java <c>Item</c> interface's default methods, for implementations of
/// <see cref="IItem"/> to call (.NET Framework has no default interface methods). An item is
/// a sequence of one item: itself.
/// </summary>
internal static class ItemDefaults
{
    /// <summary>The string value: the <see cref="IGroundedValue.UnicodeStringValue"/> as a .NET string.</summary>
    /// <param name="item">The item.</param>
    public static string StringValue(IItem item) =>
        (item ?? throw new ArgumentNullException(nameof(item))).UnicodeStringValue.ToString();

    /// <summary>The item itself for position 0, otherwise null.</summary>
    /// <param name="item">The item.</param>
    /// <param name="n">The position, from 0.</param>
    public static IItem? ItemAt(IItem item, int n) => n == 0 ? item : null;

    /// <summary>The item itself if the range includes position 0, otherwise the empty sequence.</summary>
    /// <param name="item">The item.</param>
    /// <param name="start">The first position, from 0.</param>
    /// <param name="length">The number of items.</param>
    public static IGroundedValue Subsequence(IItem item, int start, int length) =>
        start <= 0 && (start + length) > 0 ? item : EmptySequence.Instance;

    /// <summary>An iterator over the item alone.</summary>
    /// <param name="item">The item.</param>
    public static SingletonIterator Iterate(IItem item) => (SingletonIterator)SingletonIterator.MakeIterator(item);
}
