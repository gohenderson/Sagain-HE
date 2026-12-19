// Ported from net/sf/saxon/om/Item.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Om;

/// <summary>
/// An item in the XDM data model: a node, an atomic value, a function item, a map or an
/// array. An item is also a sequence of length one. (Java <c>Item</c>.)
/// </summary>
/// <remarks>
/// .NET Framework has no default interface methods, so the Java's defaults (<c>head()</c> is
/// the item itself, its length is 1, and so on) are implemented by each class. Not ported:
/// <c>isStreamed()</c> (streaming isn't in Saxon-HE).
/// </remarks>
internal interface IItem : IGroundedValue
{
    /// <summary>The genre of the item: atomic value, node, function and so on.</summary>
    Genre Genre { get; }

    /// <summary>The typed value of the item.</summary>
    /// <exception cref="Trans.XPathException">The item can't be atomized (a function item, say).</exception>
    IAtomicSequence Atomize();

    /// <summary>
    /// The item's label (XDM 4.0), a map, or null if it has none. (Java <c>getLabel()</c>,
    /// which by default is null.)
    /// </summary>
    Ma.Map.MapItem? Label { get; }
}
