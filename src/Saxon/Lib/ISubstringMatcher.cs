// Ported from net/sf/saxon/lib/SubstringMatcher.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;

namespace Sagain.Lib;

/// <summary>A collation that can also find substrings (for <c>contains</c>, <c>starts-with</c> and friends).</summary>
internal interface ISubstringMatcher : IStringCollator
{
    /// <summary>Whether <paramref name="s1"/> contains <paramref name="s2"/>.</summary>
    bool Contains(UnicodeString s1, UnicodeString s2);

    /// <summary>Whether <paramref name="s1"/> starts with <paramref name="s2"/>.</summary>
    bool StartsWith(UnicodeString s1, UnicodeString s2);

    /// <summary>Whether <paramref name="s1"/> ends with <paramref name="s2"/>.</summary>
    bool EndsWith(UnicodeString s1, UnicodeString s2);

    /// <summary>The part of <paramref name="s1"/> before the first <paramref name="s2"/>, or "".</summary>
    UnicodeString SubstringBefore(UnicodeString s1, UnicodeString s2);

    /// <summary>The part of <paramref name="s1"/> after the first <paramref name="s2"/>, or "".</summary>
    UnicodeString SubstringAfter(UnicodeString s1, UnicodeString s2);
}
