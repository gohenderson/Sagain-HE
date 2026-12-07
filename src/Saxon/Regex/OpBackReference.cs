// Ported from net/sf/saxon/regex/OpBackReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Sort;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>A back-reference, <c>\n</c>: matches what group n captured.</summary>
internal sealed class OpBackReference(int groupNr) : Operation
{
    public override int MatchesEmptyString() => 0; // no information available

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        // Get the start and end of the backref
        var s = matcher.StartBackref![groupNr];
        var e = matcher.EndBackref![groupNr];
        // We don't know the backref yet
        if (s == -1 || e == -1)
        {
            return EmptyIntIterator.Instance;
        }
        // The backref is empty size
        if (s == e)
        {
            return new IntSingletonIterator(position);
        }
        // Get the length of the backref
        var l = e - s;
        // If there's not enough input left, give up.
        var search = matcher.Search;
        if (position + l - 1 >= search.Length)
        {
            return EmptyIntIterator.Instance;
        }
        if (matcher.Program.Flags.IsCaseIndependent)
        {
            for (var i = 0; i < l; i++)
            {
                if (!REMatcher.EqualCaseBlind(search.CodePointAt(position + i), search.CodePointAt(s + i)))
                {
                    return EmptyIntIterator.Instance;
                }
            }
        }
        else
        {
            for (var i = 0; i < l; i++)
            {
                if (search.CodePointAt(position + i) != search.CodePointAt(s + i))
                {
                    return EmptyIntIterator.Instance;
                }
            }
        }
        return new IntSingletonIterator(position + l);
    }

    public override string Display() => "\\" + groupNr;
}
