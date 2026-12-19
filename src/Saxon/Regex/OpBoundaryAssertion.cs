// Ported from net/sf/saxon/regex/OpBoundaryAssertion.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Regex.CharClass;
using Sagain.Z;

namespace Sagain.Regex;

/// <summary><c>\b</c> or <c>\B</c> (XPath 4.0): at a word boundary, or not.</summary>
internal sealed class OpBoundaryAssertion(bool positive) : Operation
{
    public override int GetMatchLength() => 0;

    public override int MatchesEmptyString() => positive ? MatchesZlsAtStart | MatchesZlsAtEnd : 0;

    public override bool IsAssertion() => true;

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var search = matcher.Search;
        // Assume a non-word character before and after the string
        var prev = position == 0 ? '@' : search.CodePointAt(position - 1);
        var next = position == search.Length ? '@' : search.CodePointAt(position);
        var atBoundary = Categories.EscapeW.Test(prev) != Categories.EscapeW.Test(next);
        return atBoundary == positive ? new IntSingletonIterator(position) : EmptyIntIterator.Instance;
    }

    public override string Display() => positive ? "\\b" : "\\B";
}
