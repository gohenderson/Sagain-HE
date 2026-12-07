// Ported from net/sf/saxon/regex/OpGreedyFixed.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Sort;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>A greedy repetition of an operation whose matches all have the same length.</summary>
internal sealed class OpGreedyFixed : OpRepeat
{
    private readonly int _len;

    internal OpGreedyFixed(Operation op, int min, int max, int len)
        : base(op, min, max, true)
    {
        _len = len;
    }

    public override int GetMatchLength() => Min == Max ? Min * _len : -1;

    public override int MatchesEmptyString() => Min == 0 ? MatchesZlsAnywhere : Op.MatchesEmptyString();

    public override Operation Optimize(REProgram program, REFlags flags)
    {
        if (Max == 0)
        {
            return new OpNothing();
        }
        if (Op.GetMatchLength() == 0)
        {
            return Op;
        }
        Op = Op.Optimize(program, flags);
        return this;
    }

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var guard = matcher.Search.Length32;
        if (Max < int.MaxValue)
        {
            guard = Math.Min(guard, position + (_len * Max));
        }
        if (position >= guard && Min > 0)
        {
            return EmptyIntIterator.Instance;
        }
        var p = position;
        var matches = 0;
        while (p <= guard)
        {
            var it = Op.IterateMatches(matcher, p);
            var matched = false;
            if (it.HasNext())
            {
                matched = true;
                it.Next();
            }
            if (matched)
            {
                matches++;
                p += _len;
                if (matches == Max)
                {
                    break;
                }
            }
            else
            {
                break;
            }
        }
        if (matches < Min)
        {
            return EmptyIntIterator.Instance;
        }
        return new IntStepIterator(p, -_len, position + (_len * Min));
    }
}
