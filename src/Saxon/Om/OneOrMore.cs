// Ported from net/sf/saxon/om/OneOrMore.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Om;

/// <summary>A sequence of one or more items of a type. (Java <c>OneOrMore</c>.)</summary>
/// <typeparam name="T">The type of the items.</typeparam>
internal class OneOrMore<T> : ZeroOrMore<T>
    where T : class, IItem
{
    /// <summary>A sequence of a list's items; the list is held, not copied, so don't change it.</summary>
    /// <exception cref="ArgumentException">The list is empty.</exception>
    public OneOrMore(IReadOnlyList<T> content)
        : base(content)
    {
        if (content.Count == 0)
        {
            throw new ArgumentException("A OneOrMore can't be empty", nameof(content));
        }
    }
}

/// <summary>Helpers for <see cref="OneOrMore{T}"/>.</summary>
internal static class OneOrMore
{
    /// <summary>A sequence of a sequence's items, read now.</summary>
    /// <exception cref="Trans.XPathException">Reading the sequence failed.</exception>
    /// <exception cref="ArgumentException">The sequence is empty.</exception>
    public static OneOrMore<IItem> MakeOneOrMore(ISequence sequence)
    {
        if (sequence is null)
        {
            throw new ArgumentNullException(nameof(sequence));
        }
        var content = new List<IItem>();
        SequenceTool.Supply(sequence.Iterate(), content.Add);
        if (content.Count == 0)
        {
            throw new ArgumentException("A OneOrMore can't be empty", nameof(sequence));
        }
        return new OneOrMore<IItem>(content);
    }
}
