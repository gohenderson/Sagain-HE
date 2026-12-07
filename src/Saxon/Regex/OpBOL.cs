// Ported from net/sf/saxon/regex/OpBOL.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Sort;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary><c>^</c>: the start of the input (or of a line, with the <c>m</c> flag).</summary>
internal sealed class OpBOL : Operation
{
    public override int GetMatchLength() => 0;

    public override int MatchesEmptyString() => MatchesZlsAtStart;

    public override bool IsAssertion() => true;

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        // Fail if we're not at the start of the string
        if (position != 0)
        {
            // If we're multiline matching, we could still be at the start of a line
            if (matcher.Program.Flags.IsMultiLine)
            {
                // Continue if at the start of a line
                if (matcher.IsNewline(position - 1) && !(position >= matcher.Search.Length))
                {
                    return new IntSingletonIterator(position);
                }
            }
            return EmptyIntIterator.Instance;
        }
        return new IntSingletonIterator(position);
    }

    public override string Display() => "^";
}
