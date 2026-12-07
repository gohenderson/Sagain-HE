// Ported from net/sf/saxon/regex/Operation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Regex.CharClass;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>
/// An operation (instruction) of a compiled regular expression: a node of the operation tree,
/// with a subclass for each kind.
/// </summary>
internal abstract class Operation
{
    protected internal const int MatchesZlsAtStart = 1;
    protected internal const int MatchesZlsAtEnd = 2;
    protected internal const int MatchesZlsAnywhere = 7;
    protected internal const int MatchesZlsNever = 1024;

    /// <summary>
    /// An iterator over the end positions of every match of this operation that starts at
    /// <paramref name="position"/>; it may record captured groups in the matcher.
    /// </summary>
    public abstract IIntIterator IterateMatches(REMatcher matcher, int position);

    /// <summary>The length of every match, if they all have the same; otherwise -1.</summary>
    public virtual int GetMatchLength() => -1;

    /// <summary>The length of the shortest match.</summary>
    public virtual int GetMinimumMatchLength()
    {
        var fixedLength = GetMatchLength();
        return Math.Max(fixedLength, 0);
    }

    /// <summary>
    /// Whether the operation is known statically to match a zero-length string: one of the
    /// <c>MatchesZls…</c> constants, or 0 if it isn't known (as with back-references).
    /// </summary>
    public abstract int MatchesEmptyString();

    /// <summary>Whether the operation contains capturing groups (not counting itself).</summary>
    public virtual bool ContainsCapturingExpressions() => false;

    /// <summary>Whether the operation is a zero-width assertion.</summary>
    public virtual bool IsAssertion() => false;

    /// <summary>Whether the operation may appear in a lookbehind.</summary>
    public virtual bool IsAllowedWithinLookbehind() => false;

    /// <summary>
    /// The characters that can start a non-empty match (possibly more, never fewer).
    /// </summary>
    public virtual ICharacterClass GetInitialCharacterClass(bool caseBlind) => EmptyCharacterClass.Complement;

    /// <summary>The operation optimized.</summary>
    public virtual Operation Optimize(REProgram program, REFlags flags) => this;

    /// <summary>The operation written as a (possibly abbreviated) regular expression.</summary>
    public abstract string Display();

    /// <summary>The greatest depth of nested repetition within the operation.</summary>
    public virtual int GetMaxLoopingDepth() => 0;

    /// <summary>
    /// Guards against an endless run of zero-length matches: after a certain number at the same
    /// position, it stops.
    /// </summary>
    protected internal sealed class ForceProgressIterator : IIntIterator
    {
        private readonly IIntIterator _base;
        private int _countZeroLength;
        private int _currentPos = -1;
        private readonly int _loopingDepth;
        private int _maxTries = 10;

        public ForceProgressIterator(IIntIterator @base, int loopingDepth)
        {
            _base = @base;
            _loopingDepth = Math.Max(loopingDepth, 1);
        }

        public bool HasNext() => _countZeroLength <= _maxTries && _base.HasNext();

        public int Next()
        {
            var p = _base.Next();
            if (p == _currentPos)
            {
                _countZeroLength++;
            }
            else
            {
                _countZeroLength = 0;
                _currentPos = p;
                // See bug #6426. An upper bound on the number of different ways that a position
                // p in the input can be reached, essentially ((p+2) ^ n)/2 where n is the
                // maximum depth of looping.
                var limit = Math.Min(int.MaxValue, Math.Pow(_currentPos + 2, _loopingDepth) / 2);
                _maxTries = (int)limit;
            }
            return p;
        }
    }
}
