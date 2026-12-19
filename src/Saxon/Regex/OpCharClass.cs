// Ported from net/sf/saxon/regex/OpCharClass.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr.Sort;
using Sagain.Regex.CharClass;
using Sagain.Z;

namespace Sagain.Regex;

/// <summary>One character from a class.</summary>
internal sealed class OpCharClass(IIntPredicateProxy predicate) : Operation
{
    public IIntPredicateProxy Predicate { get; } = predicate;

    public override int GetMatchLength() => 1;

    public override int MatchesEmptyString() => MatchesZlsNever;

    public override ICharacterClass GetInitialCharacterClass(bool caseBlind) =>
        Predicate as ICharacterClass ?? base.GetInitialCharacterClass(caseBlind);

    public override bool IsAllowedWithinLookbehind() => true;

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var input = matcher.Search;
        if (position < input.Length && Predicate.Test(input.CodePointAt(position)))
        {
            return new IntSingletonIterator(position + 1);
        }
        return EmptyIntIterator.Instance;
    }

    // The Java writes each range of an IntRangeSet from the second range's points, and ends with
    // "[" (SAXON-BUGS.md); the port writes each range's own. No IntSetPredicate reaches here from
    // the compiler, which makes character classes, so neither shows in Saxon's messages.
    public override string Display()
    {
        if (Predicate is IntSetPredicate setPredicate)
        {
            var s = setPredicate.IntSet;
            if (s is IntSingletonSet singleton)
            {
                return ((char)singleton.Member).ToString();
            }
            if (s is IntRangeSet irs)
            {
                var fsb = new StringBuilder(64);
                fsb.Append('[');
                for (var i = 0; i < irs.NumberOfRanges; i++)
                {
                    fsb.Append((char)irs.GetStartPoints()[i]);
                    fsb.Append('-');
                    fsb.Append((char)irs.GetEndPoints()[i]);
                }
                fsb.Append(']');
                return fsb.ToString();
            }
        }
        return "[....]";
    }
}
