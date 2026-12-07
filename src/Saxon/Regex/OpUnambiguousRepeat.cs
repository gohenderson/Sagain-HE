// Ported from net/sf/saxon/regex/OpUnambiguousRepeat.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Sort;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>
/// A repetition that can't be ambiguous, because what follows can't match where the repeated
/// operation does: it takes as many matches as it can and never backtracks.
/// </summary>
internal sealed class OpUnambiguousRepeat : OpRepeat
{
    internal OpUnambiguousRepeat(Operation op, int min, int max)
        : base(op, min, max, true)
    {
    }

    public override int MatchesEmptyString() => Min == 0 ? MatchesZlsAnywhere : Op.MatchesEmptyString();

    public override int GetMatchLength() =>
        Op.GetMatchLength() != -1 && Min == Max ? Op.GetMatchLength() * Min : -1;

    public override int GetMaxLoopingDepth() => Op.GetMaxLoopingDepth() + 1;

    public override Operation Optimize(REProgram program, REFlags flags)
    {
        Op = Op.Optimize(program, flags);
        return this;
    }

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var guard = matcher.Search.Length32;
        var p = position;
        var matches = 0;
        while (matches < Max && p <= guard)
        {
            var it = Op.IterateMatches(matcher, p);
            if (it.HasNext())
            {
                matches++;
                p = it.Next();
            }
            else
            {
                break;
            }
        }
        return matches < Min ? EmptyIntIterator.Instance : new IntSingletonIterator(p);
    }
}
