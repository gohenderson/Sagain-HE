// Ported from net/sf/saxon/om/FocusIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// An iterator that keeps track of the focus: the current item and its position, as XPath's
/// <c>.</c>, <c>position()</c> and <c>last()</c> see them. (Java <c>FocusIterator</c>.)
/// </summary>
public interface IFocusIterator : ISequenceIterator
{
    /// <summary>
    /// The item the last call of <see cref="ISequenceIterator.Next"/> returned: null before the
    /// first call, and null at the end.
    /// </summary>
    IItem? Current { get; }

    /// <summary>
    /// The position of the current item, counting from 1: 0 before the first call of
    /// <see cref="ISequenceIterator.Next"/>. At the end it's 0 or less (-1 is preferred, but
    /// not every iterator does it).
    /// </summary>
    int Position { get; }

    /// <summary>The position of the last item: the number of items in the sequence.</summary>
    /// <exception cref="Trans.XPathException">Reading the sequence failed.</exception>
    int GetLength();
}
