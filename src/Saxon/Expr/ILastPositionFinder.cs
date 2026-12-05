// Ported from net/sf/saxon/expr/LastPositionFinder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr;

/// <summary>
/// An iterator that can say how many items its sequence has (XPath's <c>last()</c>) without
/// being read. (Java <c>LastPositionFinder</c>.)
/// </summary>
public interface ILastPositionFinder
{
    /// <summary>
    /// Whether <see cref="GetLength"/> can be called. Ask first: some iterators can answer only
    /// sometimes (usually because they pass the question on to another iterator).
    /// </summary>
    bool SupportsGetLength { get; }

    /// <summary>
    /// The number of items in the sequence, wherever the iterator is; asking doesn't move it.
    /// Undefined once <see cref="Om.ISequenceIterator.Next"/> has returned null. Call it only
    /// when <see cref="SupportsGetLength"/> is true.
    /// </summary>
    /// <exception cref="Trans.XPathException">Evaluating the sequence to count it failed.</exception>
    int GetLength();
}
