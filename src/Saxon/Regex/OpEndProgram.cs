// Ported from net/sf/saxon/regex/OpEndProgram.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Sort;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>The end of the program: matches if the match need not reach the end of the input, or does.</summary>
internal sealed class OpEndProgram : Operation
{
    public override int GetMatchLength() => 0;

    public override int MatchesEmptyString() => MatchesZlsAnywhere;

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        // An anchored match is successful only if we are at the end of the string.
        // Otherwise, match has succeeded unconditionally
        if (matcher.AnchoredMatch)
        {
            return position >= matcher.Search.Length ? new IntSingletonIterator(position) : EmptyIntIterator.Instance;
        }
        return new IntSingletonIterator(position);
    }

    public override string Display() => "\\Z";
}
