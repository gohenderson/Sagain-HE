// Ported from net/sf/saxon/regex/OpLookbehind.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Sort;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>A lookbehind assertion (XPath 4.0): <c>(?&lt;=…)</c> or <c>(?&lt;!…)</c>, of fixed-length alternatives.</summary>
internal sealed class OpLookbehind : Operation
{
    private readonly bool _positive;
    private readonly Operation _childOp;
    private readonly List<Operation> _alternatives = [];

    internal OpLookbehind(Operation childOp, bool positive)
    {
        _childOp = childOp;
        if (!childOp.IsAllowedWithinLookbehind())
        {
            throw new RESyntaxException("Disallowed construct within lookbehind: " + childOp.Display());
        }
        if (childOp is OpChoice choice)
        {
            foreach (var op in choice.Branches)
            {
                if (op.GetMatchLength() == -1)
                {
                    throw new RESyntaxException("Lookbehind alternatives must all be fixed-length");
                }
                _alternatives.Add(op);
            }
        }
        else
        {
            if (childOp.GetMatchLength() == -1)
            {
                throw new RESyntaxException("Lookbehind expressions must be fixed-length");
            }
            _alternatives.Add(childOp);
        }
        _positive = positive;
    }

    public override int GetMatchLength() => 0;

    public override int MatchesEmptyString() => 0;

    public override bool IsAssertion() => true;

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var foundMatch = false;
        foreach (var op in _alternatives)
        {
            var len = op.GetMatchLength();
            if (len <= position)
            {
                var prev = op.IterateMatches(matcher, position - len);
                if (prev.HasNext())
                {
                    foundMatch = true;
                    break;
                }
            }
        }
        return foundMatch == _positive ? new IntSingletonIterator(position) : EmptyIntIterator.Instance;
    }

    public override string Display() => "(?<" + (_positive ? '=' : '!') + _childOp.Display() + ")";
}
