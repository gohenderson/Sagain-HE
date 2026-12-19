// Ported from net/sf/saxon/regex/OpRepeat.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr.Sort;
using Sagain.Regex.CharClass;
using Sagain.Z;

namespace Sagain.Regex;

/// <summary>A repetition of an operation, greedy or reluctant, between a minimum and a maximum number of times.</summary>
internal class OpRepeat : Operation
{
    internal Operation Op;
    internal int Min;
    internal int Max;
    internal bool Greedy;
    private int _loopingDepth = -1;

    internal OpRepeat(Operation op, int min, int max, bool greedy)
    {
        Op = op;
        Min = min;
        Max = max;
        Greedy = greedy;
    }

    internal Operation GetRepeatedOperation() => Op;

    public override int MatchesEmptyString() => Min == 0 ? MatchesZlsAnywhere : Op.MatchesEmptyString();

    public override bool ContainsCapturingExpressions() => Op is OpCapture || Op.ContainsCapturingExpressions();

    public override ICharacterClass GetInitialCharacterClass(bool caseBlind) => Op.GetInitialCharacterClass(caseBlind);

    public override int GetMatchLength() => Min == Max && Op.GetMatchLength() >= 0 ? Min * Op.GetMatchLength() : -1;

    public override int GetMinimumMatchLength() => Min * Op.GetMinimumMatchLength();

    public override int GetMaxLoopingDepth()
    {
        if (_loopingDepth < 0)
        {
            _loopingDepth = Op.GetMaxLoopingDepth() + 1;
        }
        return _loopingDepth;
    }

    public override Operation Optimize(REProgram program, REFlags flags)
    {
        Op = Op.Optimize(program, flags);
        if (Min == 0 && Op.MatchesEmptyString() == MatchesZlsAnywhere)
        {
            // turns (a?)* into (a?)+
            Min = 1;
        }
        return this;
    }

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var iterators = new Stack<IIntIterator>();
        var positions = new Stack<int>();
        var bound = Math.Min(Max, matcher.Search.Length32 - position + 1);
        var p = position;
        if (Greedy)
        {
            // Prime the stacks first with iterators up to the maximum length, stopping if there is no match
            if (Min == 0 && !matcher.History.IsDuplicateZeroLengthMatch(this, position))
            {
                // add a match at the current position if zero occurrences are allowed
                iterators.Push(new IntSingletonIterator(position));
                positions.Push(p);
            }
            for (var i = 0; i < bound; i++)
            {
                var it = Op.IterateMatches(matcher, p);
                if (it.HasNext())
                {
                    p = it.Next();
                    iterators.Push(it);
                    positions.Push(p);
                }
                else if (iterators.Count == 0)
                {
                    return EmptyIntIterator.Instance;
                }
                else
                {
                    break;
                }
            }
            // Now return an iterator which returns all the matching positions in order
            return new ForceProgressIterator(new GreedyIterator(this, matcher, iterators, positions, bound), GetMaxLoopingDepth());
        }
        // reluctant (non-greedy) repeat; rewritten for bug 3902
        return new ForceProgressIterator(new ReluctantIterator(this, matcher, position), GetMaxLoopingDepth());
    }

    private sealed class GreedyIterator(OpRepeat repeat, REMatcher matcher, Stack<IIntIterator> iterators,
                                        Stack<int> positions, int bound) : IIntIterator
    {
        private bool _primed = true;

        private void Advance()
        {
            var top = iterators.Peek();
            if (top.HasNext())
            {
                var p = top.Next();
                positions.Pop();
                positions.Push(p);
                while (iterators.Count < bound)
                {
                    // bug 3787
                    var it = repeat.Op.IterateMatches(matcher, p);
                    if (it.HasNext())
                    {
                        p = it.Next();
                        iterators.Push(it);
                        positions.Push(p);
                    }
                    else
                    {
                        break;
                    }
                }
            }
            else
            {
                iterators.Pop();
                positions.Pop();
            }
        }

        public bool HasNext()
        {
            if (_primed && iterators.Count >= repeat.Min)
            {
                return iterators.Count != 0;
            }
            if (iterators.Count == 0)
            {
                return false;
            }
            do
            {
                Advance();
            }
            while (iterators.Count < repeat.Min && iterators.Count != 0);
            return iterators.Count != 0;
        }

        public int Next()
        {
            _primed = false;
            return positions.Peek();
        }
    }

    private sealed class ReluctantIterator(OpRepeat repeat, REMatcher matcher, int position) : IIntIterator
    {
        private int _pos = position;
        private int _counter;

        private void Advance()
        {
            var it = repeat.Op.IterateMatches(matcher, _pos);
            if (it.HasNext())
            {
                _pos = it.Next();
                if (++_counter > repeat.Max)
                {
                    _pos = -1;
                }
            }
            else if (repeat.Min == 0 && _counter == 0)
            {
                _counter++;
            }
            else
            {
                _pos = -1;
            }
        }

        public bool HasNext()
        {
            do
            {
                Advance();
            }
            while (_counter < repeat.Min && _pos >= 0);
            return _pos >= 0;
        }

        public int Next() => _pos;
    }

    public override string Display()
    {
        string quantifier;
        if (Min == 0 && Max == int.MaxValue)
        {
            quantifier = "*";
        }
        else if (Min == 1 && Max == int.MaxValue)
        {
            quantifier = "+";
        }
        else if (Min == 0 && Max == 1)
        {
            quantifier = "?";
        }
        else
        {
            quantifier = "{" + Min.ToString(CultureInfo.InvariantCulture) + "," + Max.ToString(CultureInfo.InvariantCulture) + "}";
        }
        if (!Greedy)
        {
            quantifier += "?";
        }
        return Op.Display() + quantifier;
    }
}
