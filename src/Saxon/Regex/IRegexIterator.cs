// Ported from net/sf/saxon/regex/RegexIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Regex;

/// <summary>
/// An iterator over the matching and non-matching substrings of a string, which can say which
/// each is and what groups a match captured.
/// </summary>
internal interface IRegexIterator : ISequenceIterator
{
    /// <summary>The next substring, or null at the end.</summary>
    new StringValue? Next();

    /// <summary>Whether the current substring is a match.</summary>
    bool IsMatching { get; }

    /// <summary>The number of groups in the current match, counting group 0.</summary>
    int NumberOfGroups { get; }

    /// <summary>What a group captured in the current match (empty if nothing), or null if the current substring isn't a match.</summary>
    UnicodeString? GetRegexGroup(int number);

    /// <summary>Reports the current match to a handler, with the start and end of each captured group.</summary>
    void ProcessMatchingSubstring(IRegexMatchHandler action);
}

/// <summary>Receives a match with its captured groups, from <see cref="IRegexIterator.ProcessMatchingSubstring"/>.</summary>
internal interface IRegexMatchHandler
{
    /// <summary>Characters of the match.</summary>
    void Characters(UnicodeString s);

    /// <summary>The start of a captured group.</summary>
    void OnGroupStart(int groupNumber);

    /// <summary>The end of a captured group.</summary>
    void OnGroupEnd(int groupNumber);

    /// <summary>A group captured by a lookahead, beyond the match (XPath 4.0).</summary>
    void OnLookaheadGroup(int groupNumber, int position, UnicodeString value);
}
