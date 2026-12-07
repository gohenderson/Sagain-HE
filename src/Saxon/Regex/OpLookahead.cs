// Ported from net/sf/saxon/regex/OpLookahead.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Sort;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>A lookahead assertion (XPath 4.0): <c>(?=…)</c> or <c>(?!…)</c>.</summary>
internal sealed class OpLookahead(Operation childOp, bool positive) : Operation
{
    private Operation _childOp = childOp;

    public override int GetMatchLength() => 0;

    public override int MatchesEmptyString() => 0;

    public override bool IsAssertion() => true;

    public override Operation Optimize(REProgram program, REFlags flags)
    {
        _childOp = _childOp.Optimize(program, flags);
        return this;
    }

    public override int GetMaxLoopingDepth() => _childOp.GetMaxLoopingDepth();

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var basis = _childOp.IterateMatches(matcher, position);
        if (basis.HasNext() == positive)
        {
            // Need to call basis.Next() in case this captures any captured groups
            if (positive)
            {
                basis.Next();
            }
            return new IntSingletonIterator(position);
        }
        return EmptyIntIterator.Instance;
    }

    public override string Display() => "(?" + (positive ? '=' : '!') + _childOp.Display() + ")";
}
