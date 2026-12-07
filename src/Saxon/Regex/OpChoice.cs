// Ported from net/sf/saxon/regex/OpChoice.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Regex.CharClass;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>A choice between branches, <c>a|b|c</c>, tried in order.</summary>
internal sealed class OpChoice(List<Operation> branches) : Operation
{
    internal List<Operation> Branches { get; } = branches;

    public override int GetMatchLength()
    {
        var fixedLength = Branches[0].GetMatchLength();
        for (var i = 1; i < Branches.Count; i++)
        {
            if (Branches[i].GetMatchLength() != fixedLength)
            {
                return -1;
            }
        }
        return fixedLength;
    }

    public override int GetMinimumMatchLength()
    {
        var min = Branches[0].GetMinimumMatchLength();
        for (var i = 1; i < Branches.Count; i++)
        {
            var m = Branches[i].GetMinimumMatchLength();
            if (m < min)
            {
                min = m;
            }
        }
        return min;
    }

    public override int MatchesEmptyString()
    {
        var m = 0;
        foreach (var branch in Branches)
        {
            var b = branch.MatchesEmptyString();
            if (b != MatchesZlsNever)
            {
                m |= b;
            }
        }
        return m;
    }

    public override bool IsAllowedWithinLookbehind()
    {
        foreach (var op in Branches)
        {
            if (!op.IsAllowedWithinLookbehind())
            {
                return false;
            }
            if (op.GetMatchLength() == -1)
            {
                throw new RESyntaxException("Lookbehind alternatives must all be fixed-length");
            }
        }
        return true;
    }

    public override bool ContainsCapturingExpressions()
    {
        foreach (var o in Branches)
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
        foreach (var o in Branches)
        {
            result = RECompiler.MakeUnion(result, o.GetInitialCharacterClass(caseBlind));
        }
        return result;
    }

    public override int GetMaxLoopingDepth()
    {
        var max = 0;
        foreach (var o in Branches)
        {
            max = Math.Max(max, o.GetMaxLoopingDepth());
        }
        return max;
    }

    public override Operation Optimize(REProgram program, REFlags flags)
    {
        for (var i = 0; i < Branches.Count; i++)
        {
            var o1 = Branches[i];
            var o2 = o1.Optimize(program, flags);
            if (o1 != o2)
            {
                Branches[i] = o2;
            }
        }
        return this;
    }

    public override IIntIterator IterateMatches(REMatcher matcher, int position) =>
        new ChoiceIterator(this, matcher, position);

    private sealed class ChoiceIterator(OpChoice choice, REMatcher matcher, int position) : IIntIterator
    {
        private int _branch;
        private IIntIterator? _currentIter;

        public bool HasNext()
        {
            while (true)
            {
                if (_currentIter is null)
                {
                    if (_branch < choice.Branches.Count)
                    {
                        matcher.ClearCapturedGroupsBeyond(position);
                        var currentOp = choice.Branches[_branch++];
                        _currentIter = currentOp.IterateMatches(matcher, position);
                    }
                    else
                    {
                        return false;
                    }
                }
                if (_currentIter.HasNext())
                {
                    return true;
                }
                _currentIter = null;
            }
        }

        public int Next() => _currentIter!.Next();
    }

    public override string Display()
    {
        var fsb = new StringBuilder(64);
        fsb.Append("(?:");
        var first = true;
        foreach (var branch in Branches)
        {
            if (first)
            {
                first = false;
            }
            else
            {
                fsb.Append('|');
            }
            fsb.Append(branch.Display());
        }
        fsb.Append(')');
        return fsb.ToString();
    }
}
