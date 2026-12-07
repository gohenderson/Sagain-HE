// Ported from net/sf/saxon/regex/OpTrace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Z;

namespace Saxon.Regex;

/// <summary>
/// Wraps an operation to write its matching to the console, for debugging the engine. The
/// compiler adds it only when its <c>Tracing</c> switch is on, which it isn't.
/// </summary>
internal sealed class OpTrace(Operation @base) : Operation
{
    private static int _counter;
    private Operation _base = @base;

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var baseIter = _base.IterateMatches(matcher, position);
        var iterNr = _counter++;
        var iterName = baseIter.GetType().Name;
        Console.Error.WriteLine("Iterating over " + _base.GetType().Name + " " + _base.Display() +
                                " at position " + position + " returning " + iterName + " " + iterNr);
        return new TraceIterator(baseIter, iterNr);
    }

    private sealed class TraceIterator(IIntIterator baseIter, int iterNr) : IIntIterator
    {
        public bool HasNext()
        {
            var b = baseIter.HasNext();
            Console.Error.WriteLine("IntIterator " + iterNr + " hasNext() = " + (b ? "true" : "false"));
            return b;
        }

        public int Next()
        {
            var n = baseIter.Next();
            Console.Error.WriteLine("IntIterator " + iterNr + " next() = " + n);
            return n;
        }
    }

    public override int GetMatchLength() => _base.GetMatchLength();

    public override int MatchesEmptyString() => _base.MatchesEmptyString();

    public override int GetMaxLoopingDepth() => _base.GetMaxLoopingDepth();

    public override Operation Optimize(REProgram program, REFlags flags)
    {
        _base = _base.Optimize(program, flags);
        return this;
    }

    public override string Display() => _base.Display();
}
