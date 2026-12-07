// Ported from net/sf/saxon/regex/REProgram.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Str;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>A compiled regular expression: its optimized operation tree, and what's known of it to speed matching.</summary>
internal sealed class REProgram
{
    internal const int OptHasBackrefs = 1;
    internal const int OptHasBol = 2;

    internal Operation Operation;
    internal REFlags Flags;
    internal UnicodeString? Prefix;
    internal IIntPredicateProxy? InitialCharClass;
    internal readonly List<RegexPrecondition> Preconditions = [];
    internal int MinimumLength;
    internal int FixedLength = -1;
    internal int OptimizationFlags;
    internal int MaxParens;

    /// <summary>A program from its top operation, its number of capturing groups (plus 1) and its flags.</summary>
    public REProgram(Operation operation, int parens, REFlags flags)
    {
        Flags = flags;
        Operation = operation;
        SetOperation(operation);
        MaxParens = parens;
    }

    // As in the Java, the tests below are made on the operation as it was before optimization.
    private void SetOperation(Operation operation)
    {
        Operation = operation;
        OptimizationFlags = 0;
        Prefix = null;
        Operation = operation.Optimize(this, Flags);
        if (operation is OpSequence sequence)
        {
            var first = sequence.Operations[0];
            if (first is OpBOL)
            {
                OptimizationFlags |= OptHasBol;
            }
            else if (first is OpAtom atom)
            {
                Prefix = atom.Atom;
            }
            else if (first is OpCharClass charClass)
            {
                InitialCharClass = charClass.Predicate;
            }
            AddPrecondition(operation, -1, 0);
        }
        MinimumLength = operation.GetMinimumMatchLength();
        FixedLength = operation.GetMatchLength();
    }

    /// <summary>
    /// How many times a sequence may backtrack before matching fails with an error, or -1 for
    /// no limit (Java: <c>getBacktrackingLimit</c> and <c>setBacktrackingLimit</c>).
    /// </summary>
    public int BacktrackingLimit { get; set; } = -1;

    private void AddPrecondition(Operation op, int fixedPosition, int minPosition)
    {
        if (op is OpAtom || op is OpCharClass)
        {
            Preconditions.Add(new RegexPrecondition(op, fixedPosition, minPosition));
        }
        else if (op is OpRepeat parent && parent.Min >= 1)
        {
            var child = parent.Op;
            if (child is OpAtom || child is OpCharClass)
            {
                if (parent.Min == 1)
                {
                    Preconditions.Add(new RegexPrecondition(parent, fixedPosition, minPosition));
                }
                else
                {
                    var parent2 = new OpRepeat(child, parent.Min, parent.Min, true);
                    Preconditions.Add(new RegexPrecondition(parent2, fixedPosition, minPosition));
                }
            }
            else
            {
                AddPrecondition(child, fixedPosition, minPosition);
            }
        }
        else if (op is OpCapture capture)
        {
            AddPrecondition(capture.ChildOp, fixedPosition, minPosition);
        }
        else if (op is OpSequence sequence)
        {
            var fp = fixedPosition;
            var mp = minPosition;
            foreach (var o in sequence.Operations)
            {
                if (o is OpBOL)
                {
                    fp = 0;
                }
                AddPrecondition(o, fp, mp);
                if (fp != -1 && o.GetMatchLength() != -1)
                {
                    fp += o.GetMatchLength();
                }
                else
                {
                    fp = -1;
                }
                mp += o.GetMinimumMatchLength();
            }
        }
    }

    /// <summary>
    /// Whether the regular expression is known statically to match a zero-length string. False
    /// means it isn't known (as with back-references).
    /// </summary>
    public bool IsNullable()
    {
        var m = Operation.MatchesEmptyString();
        return (m & Operation.MatchesZlsAnywhere) != 0;
    }
}
