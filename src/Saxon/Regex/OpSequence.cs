// Ported from net/sf/saxon/regex/OpSequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Regex.CharClass;
using Sagain.Trans;
using Sagain.Z;

namespace Sagain.Regex;

/// <summary>A sequence of operations, each matching where the one before ended.</summary>
internal sealed class OpSequence(List<Operation> operations) : Operation
{
    public List<Operation> Operations { get; } = operations;

    public override int GetMatchLength()
    {
        var len = 0;
        foreach (var o in Operations)
        {
            var i = o.GetMatchLength();
            if (i == -1)
            {
                return -1;
            }
            len += i;
        }
        return len;
    }

    public override int GetMinimumMatchLength()
    {
        var len = 0;
        foreach (var o in Operations)
        {
            len += o.GetMinimumMatchLength();
        }
        return len;
    }

    public override int MatchesEmptyString()
    {
        // The operation matches empty anywhere if every suboperation matches empty anywhere
        var matchesEmptyAnywhere = true;
        foreach (var o in Operations)
        {
            var m = o.MatchesEmptyString();
            if (m == MatchesZlsNever)
            {
                return MatchesZlsNever;
            }
            if (m != MatchesZlsAnywhere)
            {
                matchesEmptyAnywhere = false;
                break;
            }
        }
        if (matchesEmptyAnywhere)
        {
            return MatchesZlsAnywhere;
        }
        // The operation matches BOL if every suboperation matches BOL (which includes
        // the case of matching empty anywhere)
        var matchesBol = true;
        foreach (var o in Operations)
        {
            if ((o.MatchesEmptyString() & MatchesZlsAtStart) == 0)
            {
                matchesBol = false;
                break;
            }
        }
        if (matchesBol)
        {
            return MatchesZlsAtStart;
        }
        // The operation matches EOL if every suboperation matches EOL (which includes
        // the case of matching empty anywhere)
        var matchesEol = true;
        foreach (var o in Operations)
        {
            if ((o.MatchesEmptyString() & MatchesZlsAtEnd) == 0)
            {
                matchesEol = false;
                break;
            }
        }
        return matchesEol ? MatchesZlsAtEnd : 0;
    }

    public override bool IsAllowedWithinLookbehind()
    {
        foreach (var op in Operations)
        {
            if (!op.IsAllowedWithinLookbehind())
            {
                return false;
            }
        }
        return true;
    }

    public override bool ContainsCapturingExpressions()
    {
        foreach (var o in Operations)
        {
            if (o is OpCapture || o.ContainsCapturingExpressions())
            {
                return true;
            }
        }
        return false;
    }

    public override ICharacterClass GetInitialCharacterClass(bool caseBlind)
    {
        ICharacterClass result = EmptyCharacterClass.Instance;
        foreach (var o in Operations)
        {
            result = RECompiler.MakeUnion(result, o.GetInitialCharacterClass(caseBlind));
            if (o.MatchesEmptyString() == MatchesZlsNever)
            {
                return result;
            }
        }
        return result;
    }

    public override int GetMaxLoopingDepth()
    {
        var max = 0;
        foreach (var o in Operations)
        {
            max = Math.Max(max, o.GetMaxLoopingDepth());
        }
        return max;
    }

    public override string Display()
    {
        var fsb = new StringBuilder(64);
        foreach (var op in Operations)
        {
            fsb.Append(op.Display());
        }
        return fsb.ToString();
    }

    // As in the Java, the last operation isn't optimized: in the program's top-level sequence it
    // is the OpEndProgram.
    public override Operation Optimize(REProgram program, REFlags flags)
    {
        if (Operations.Count == 0)
        {
            return new OpNothing();
        }
        if (Operations.Count == 1)
        {
            return Operations[0];
        }
        for (var i = 0; i < Operations.Count - 1; i++)
        {
            var o1 = Operations[i];
            var o2 = o1.Optimize(program, flags);
            if (o1 != o2)
            {
                Operations[i] = o2;
            }
            if (o2 is OpRepeat)
            {
                var r1 = (OpRepeat)o1;
                var o1r = r1.GetRepeatedOperation();
                if (o1r is OpAtom || o1r is OpCharClass)
                {
                    var o2r = Operations[i + 1];
                    if (r1.Min == r1.Max || RECompiler.NoAmbiguity(o1r, o2r, flags.IsCaseIndependent, !r1.Greedy))
                    {
                        Operations[i] = new OpUnambiguousRepeat(o1r, r1.Min, r1.Max);
                    }
                }
            }
        }
        return this;
    }

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var savedState = ContainsCapturingExpressions() ? matcher.CaptureState() : null;
        var backtrackingLimit = matcher.Program.BacktrackingLimit;
        return new SequenceIterator(this, matcher, position, savedState, backtrackingLimit);
    }

    private sealed class SequenceIterator(OpSequence sequence, REMatcher matcher, int position,
                                          REMatcher.CapturedGroupState? savedState, int backtrackingLimit) : IIntIterator
    {
        // A stack of iterators, one for each piece in the sequence
        private readonly Stack<IIntIterator> _iterators = new();
        private bool _primed;
        private int _nextPos;

        private int Advance()
        {
            var counter = 0;
            var operations = sequence.Operations;
            while (_iterators.Count != 0)
            {
                var top = _iterators.Peek();
                while (top.HasNext())
                {
                    var p = top.Next();
                    matcher.ClearCapturedGroupsBeyond(p);
                    var i = _iterators.Count;
                    if (i >= operations.Count)
                    {
                        return p;
                    }
                    top = operations[i].IterateMatches(matcher, p);
                    _iterators.Push(top);
                }
                _iterators.Pop();
                if (backtrackingLimit >= 0 && counter++ > backtrackingLimit)
                {
                    throw new XPathException(
                        "Regex backtracking limit exceeded processing " + matcher.Operation.Display() +
                        ". Simplify the regular expression, or set Feature.REGEX_BACKTRACKING_LIMIT to -1 to remove this limit.");
                }
            }
            if (savedState is not null)
            {
                matcher.ResetState(savedState);
            }
            return -1;
        }

        public bool HasNext()
        {
            if (!_primed)
            {
                _iterators.Push(sequence.Operations[0].IterateMatches(matcher, position));
                _primed = true;
            }
            _nextPos = Advance();
            return _nextPos >= 0;
        }

        public int Next() => _nextPos;
    }
}
