// Ported from net/sf/saxon/regex/RegularExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;
using Sagain.Tree.Iter;

namespace Sagain.Regex;

/// <summary>A compiled regular expression, as the XPath functions use it.</summary>
internal interface IRegularExpression
{
    /// <summary>Whether the regular expression matches the whole of a string.</summary>
    bool Matches(UnicodeString input);

    /// <summary>Whether the regular expression matches somewhere in a string.</summary>
    bool ContainsMatch(UnicodeString input);

    /// <summary>The substrings between the matches, as <c>fn:tokenize</c> gives them.</summary>
    IAtomicIterator Tokenize(UnicodeString input);

    /// <summary>The string split into matching and non-matching substrings, as <c>fn:analyze-string</c> wants them.</summary>
    IRegexIterator Analyze(UnicodeString input);

    /// <summary>The string with each match replaced, as <c>fn:replace</c> does.</summary>
    /// <exception cref="Trans.XPathException">The replacement string is invalid (FORX0004).</exception>
    UnicodeString Replace(UnicodeString input, UnicodeString replacement);

    /// <summary>The string with each match replaced by what a function gives for it and its groups.</summary>
    UnicodeString ReplaceWith(UnicodeString input, Func<UnicodeString, UnicodeString[], UnicodeString> replacement);

    /// <summary>The flags as given.</summary>
    string Flags { get; }

    /// <summary>Whether this is the platform's own regular expression engine rather than Saxon's.</summary>
    bool IsPlatformNative { get; }
}
