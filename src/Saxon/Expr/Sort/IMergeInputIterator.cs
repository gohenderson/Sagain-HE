// New in the port: the iterators that xsl:merge reads its inputs through.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Saxon.Expr.Sort;

/// <summary>
/// An iterator over the items of the inputs of <c>xsl:merge</c>, each with its merge keys.
/// </summary>
/// <remarks>
/// The Java wraps each <see cref="ItemWithMergeKeys"/> in an item (<c>ObjectValue</c>, which
/// isn't ported) so that it can use ordinary sequence iterators; the port has its own iterator.
/// </remarks>
public interface IMergeInputIterator : IDisposable
{
    /// <summary>The next item and its keys, or null at the end.</summary>
    ItemWithMergeKeys? Next();
}
