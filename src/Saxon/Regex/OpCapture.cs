// Ported from net/sf/saxon/regex/OpCapture.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Z;

namespace Saxon.Regex;

/// <summary>A capturing group: records where its operation matched.</summary>
internal sealed class OpCapture(Operation childOp, int group, bool inLookahead) : Operation
{
    public Operation ChildOp { get; set; } = childOp;

    public override int GetMatchLength() => ChildOp.GetMatchLength();

    public override int GetMinimumMatchLength() => ChildOp.GetMinimumMatchLength();

    public override int MatchesEmptyString() => ChildOp.MatchesEmptyString();

    public override Operation Optimize(REProgram program, REFlags flags)
    {
        ChildOp = ChildOp.Optimize(program, flags);
        return this;
    }

    public override int GetMaxLoopingDepth() => ChildOp.GetMaxLoopingDepth();

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        if ((matcher.Program.OptimizationFlags & REProgram.OptHasBackrefs) != 0)
        {
            matcher.StartBackref![group] = position;
        }
        return new CaptureIterator(this, matcher, position, ChildOp.IterateMatches(matcher, position));
    }

    private sealed class CaptureIterator(OpCapture op, REMatcher matcher, int position, IIntIterator basis) : IIntIterator
    {
        public bool HasNext() => basis.HasNext();

        public int Next()
        {
            var next = basis.Next();
            // Increase valid paren count
            if (op.GroupNr >= matcher.CaptureStateField.ParenCount)
            {
                matcher.CaptureStateField.ParenCount = op.GroupNr + 1;
            }
            matcher.Capture(op.GroupNr, position, next, op.InLookahead);
            if ((matcher.Program.OptimizationFlags & REProgram.OptHasBackrefs) != 0)
            {
                matcher.StartBackref![op.GroupNr] = position;
                matcher.EndBackref![op.GroupNr] = next;
            }
            return next;
        }
    }

    private int GroupNr => group;

    private bool InLookahead => inLookahead;

    public override string Display() => "(" + ChildOp.Display() + ")";
}
