// Ported from net/sf/saxon/regex/OpReluctantFixed.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Z;

namespace Saxon.Regex;

/// <summary>A reluctant repetition of an operation whose matches all have the same length.</summary>
internal sealed class OpReluctantFixed : OpRepeat
{
    private readonly int _len;

    internal OpReluctantFixed(Operation op, int min, int max, int len)
        : base(op, min, max, false)
    {
        _len = len;
    }

    public override int GetMatchLength() => Min == Max ? Min * _len : -1;

    public override int MatchesEmptyString() => Min == 0 ? MatchesZlsAnywhere : Op.MatchesEmptyString();

    public override Operation Optimize(REProgram program, REFlags flags)
    {
        Op = Op.Optimize(program, flags);
        return this;
    }

    public override IIntIterator IterateMatches(REMatcher matcher, int position) =>
        new ReluctantFixedIterator(this, matcher, position);

    private sealed class ReluctantFixedIterator(OpReluctantFixed repeat, REMatcher matcher, int position) : IIntIterator
    {
        private int _pos = position;
        private int _count;
        private bool _started;

        public bool HasNext()
        {
            if (!_started)
            {
                _started = true;
                while (_count < repeat.Min)
                {
                    var child = repeat.Op.IterateMatches(matcher, _pos);
                    if (child.HasNext())
                    {
                        _pos = child.Next();
                        _count++;
                    }
                    else
                    {
                        return false;
                    }
                }
                return true;
            }
            if (_count < repeat.Max)
            {
                matcher.ClearCapturedGroupsBeyond(_pos);
                var child = repeat.Op.IterateMatches(matcher, _pos);
                if (child.HasNext())
                {
                    _pos = child.Next();
                    _count++;
                    return true;
                }
            }
            return false;
        }

        public int Next() => _pos;
    }
}
