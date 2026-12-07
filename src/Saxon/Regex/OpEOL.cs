// Ported from net/sf/saxon/regex/OpEOL.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Sort;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary><c>$</c>: the end of the input (or of a line, with the <c>m</c> flag).</summary>
internal sealed class OpEOL : Operation
{
    public override int GetMatchLength() => 0;

    public override int MatchesEmptyString() => MatchesZlsAtEnd;

    public override bool IsAssertion() => true;

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var search = matcher.Search;
        if (matcher.Program.Flags.IsMultiLine)
        {
            if (0 >= search.Length || position >= search.Length || matcher.IsNewline(position))
            {
                return new IntSingletonIterator(position);
            }
            return EmptyIntIterator.Instance;
        }
        // In spec bug 16809 we decided that '$' does not match a trailing newline when not in multiline mode
        if (0 >= search.Length || position >= search.Length)
        {
            return new IntSingletonIterator(position);
        }
        return EmptyIntIterator.Instance;
    }

    public override string Display() => "$";
}
