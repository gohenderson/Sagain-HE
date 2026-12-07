// Ported from net/sf/saxon/regex/REMatcher.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Saxon.Str;

namespace Saxon.Regex;

/// <summary>
/// Matches a compiled regular expression against strings, and holds the state of the last
/// match: the captured groups and back-references.
/// </summary>
internal sealed class REMatcher
{
    internal readonly REProgram Program;
    internal UnicodeString Search = EmptyUnicodeString.Instance;
    internal readonly History History = new();
    internal readonly int MaxParen;
    internal CapturedGroupState CaptureStateField;
    internal int[]? StartBackref;
    internal int[]? EndBackref;
    internal readonly Operation Operation;
    internal bool AnchoredMatch;

    /// <summary>A matcher for a compiled program.</summary>
    public REMatcher(REProgram program)
    {
        Program = program ?? throw new ArgumentNullException(nameof(program));
        Operation = program.Operation;
        MaxParen = program.MaxParens;
        CaptureStateField = new CapturedGroupState(MaxParen);
    }

    /// <summary>The number of groups after a successful match, counting group 0 (the whole match).</summary>
    public int ParenCount => CaptureStateField.ParenCount;

    /// <summary>What a group captured in the last match, or null.</summary>
    public UnicodeString? GetParen(int which)
    {
        int start;
        if (which < CaptureStateField.ParenCount && (start = GetParenStart(which)) >= 0)
        {
            return Search.Substring(start, GetParenEnd(which));
        }
        return null;
    }

    /// <summary>Where a group's capture starts, or -1.</summary>
    public int GetParenStart(int which) =>
        which < CaptureStateField.Startn.Length ? CaptureStateField.Startn[which] : -1;

    /// <summary>Where a group's capture ends, or -1.</summary>
    public int GetParenEnd(int which) =>
        which < CaptureStateField.Endn.Length ? CaptureStateField.Endn[which] : -1;

    /// <summary>Records a captured group.</summary>
    internal void Capture(int which, int start, int end, bool inLookahead)
    {
        CaptureStateField.Startn[which] = start;
        CaptureStateField.Endn[which] = end;
        if (inLookahead)
        {
            CaptureStateField.InLookahead[which] = true;
        }
    }

    /// <summary>Empties the captured groups that start at or after a position (except those captured in a lookahead).</summary>
    internal void ClearCapturedGroupsBeyond(int pos)
    {
        var state = CaptureStateField;
        for (var i = 0; i < state.Startn.Length; i++)
        {
            if (state.Startn[i] >= pos && !state.InLookahead[i])
            {
                state.Endn[i] = state.Startn[i];
            }
        }
        if (StartBackref is not null)
        {
            for (var i = 0; i < StartBackref.Length; i++)
            {
                if (StartBackref[i] >= pos && !state.InLookahead[i])
                {
                    EndBackref![i] = StartBackref[i];
                }
            }
        }
    }

    /// <summary>Tries a match starting at a position.</summary>
    private bool MatchAt(int i, bool anchored)
    {
        CaptureStateField.ParenCount = 1;
        AnchoredMatch = anchored;
        // Allocate backref arrays (unless optimizations indicate otherwise)
        if ((Program.OptimizationFlags & REProgram.OptHasBackrefs) != 0)
        {
            StartBackref = new int[MaxParen];
            EndBackref = new int[MaxParen];
        }
        var iter = Operation.IterateMatches(this, i);
        if (iter.HasNext())
        {
            var idx = iter.Next();
            Capture(0, i, idx, false);
            return true;
        }
        CaptureStateField.ParenCount = 0;
        return false;
    }

    /// <summary>Whether the regular expression matches the whole of a string.</summary>
    public bool IsAnchoredMatch(UnicodeString search)
    {
        Search = search;
        return MatchAt(0, true);
    }

    /// <summary>Whether the regular expression matches somewhere in a string, at or after a position.</summary>
    public bool Match(UnicodeString search, int i)
    {
        if (search is null)
        {
            throw new ArgumentNullException(nameof(search));
        }
        Search = search.Tidy();
        CaptureStateField = new CapturedGroupState(MaxParen);
        // Can we optimize the search by looking for new lines?
        if ((Program.OptimizationFlags & REProgram.OptHasBol) == REProgram.OptHasBol)
        {
            // Non multi-line matching with BOL: Must match at '0' index
            if (!Program.Flags.IsMultiLine)
            {
                return i == 0 && CheckPreconditions(i) && MatchAt(i, false);
            }
            // Multi-line matching with BOL: Seek to next line
            var nl = i;
            if (MatchAt(nl, false))
            {
                return true;
            }
            while (true)
            {
                nl = (int)search.IndexOf('\n', nl) + 1;
                if (nl >= search.Length || nl <= 0)
                {
                    return false; // "^" does not match a NL at the end of the string
                }
                if (MatchAt(nl, false))
                {
                    return true;
                }
            }
        }
        // Is the string long enough to match?
        var actualLength = search.Length32 - i;
        if (actualLength < Program.MinimumLength)
        {
            return false;
        }
        // Can we optimize the search by looking for a prefix string?
        if (Program.Prefix is null)
        {
            if (Program.InitialCharClass is not null)
            {
                // no prefix known; but the first character must match a predicate
                var pred = Program.InitialCharClass;
                for (; !(i >= search.Length32); i++)
                {
                    if (pred.Test(search.CodePointAt(i)) && MatchAt(i, false))
                    {
                        return true;
                    }
                }
                return false;
            }
            if (!CheckPreconditions(i))
            {
                return false;
            }
            // Unprefixed matching must try for a match at each character
            for (; i <= search.Length32; i++)
            {
                if (MatchAt(i, false))
                {
                    return true;
                }
            }
            return false;
        }
        // Prefix-anchored matching is possible
        var prefix = Program.Prefix;
        var prefixLength = prefix.Length32;
        var ignoreCase = Program.Flags.IsCaseIndependent;
        for (; !(i + prefixLength - 1 >= search.Length); i++)
        {
            var prefixOk = true;
            if (ignoreCase)
            {
                for (int j = i, k = 0; k < prefixLength; j++, k++)
                {
                    if (!EqualCaseBlind(search.CodePointAt(j), prefix.CodePointAt(k)))
                    {
                        prefixOk = false;
                        break;
                    }
                }
            }
            else
            {
                for (int j = i, k = 0; k < prefixLength; j++, k++)
                {
                    if (search.CodePointAt(j) != prefix.CodePointAt(k))
                    {
                        prefixOk = false;
                        break;
                    }
                }
            }
            // See if the whole prefix string matched
            if (prefixOk && MatchAt(i, false))
            {
                return true;
            }
        }
        return false;
    }

    private bool CheckPreconditions(int start)
    {
        foreach (var condition in Program.Preconditions)
        {
            if (condition.FixedPosition != -1)
            {
                var match = condition.Operation.IterateMatches(this, condition.FixedPosition).HasNext();
                if (!match)
                {
                    return false;
                }
            }
            else
            {
                var i = start;
                if (i < condition.MinPosition)
                {
                    i = condition.MinPosition;
                }
                var found = false;
                for (; !(i >= Search.Length); i++)
                {
                    if ((condition.FixedPosition == -1 || condition.FixedPosition == i) &&
                        condition.Operation.IterateMatches(this, i).HasNext())
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>Whether the regular expression matches somewhere in a string.</summary>
    public bool Match(string search) => Match(StringView.Tidy(search), 0);

    /// <summary>
    /// Splits a string at the matches of the regular expression, as Perl's <c>split</c> does.
    /// </summary>
    public List<UnicodeString> Split(UnicodeString s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var v = new List<UnicodeString>();
        var pos = 0;
        var len = s.Length32;
        while (pos < len && Match(s, pos))
        {
            var start = GetParenStart(0);
            var newpos = GetParenEnd(0);
            if (newpos == pos)
            {
                v.Add(s.Substring(pos, start + 1));
                newpos++;
            }
            else
            {
                v.Add(s.Substring(pos, start));
            }
            pos = newpos;
        }
        v.Add(s.Substring(pos, len));
        return v;
    }

    /// <summary>
    /// Replaces every match of the regular expression in a string, as <c>fn:replace</c> does:
    /// <c>$n</c> in the replacement stands for what group n captured.
    /// </summary>
    /// <exception cref="RESyntaxException">The replacement string is invalid.</exception>
    public UnicodeString Replace(UnicodeString input, UnicodeString replacement)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (replacement is null)
        {
            throw new ArgumentNullException(nameof(replacement));
        }
        UnicodeString result = EmptyUnicodeString.Instance;
        var pos = 0;
        var len = input.Length32;
        var firstMatch = true;
        var simpleReplacement = false;
        // Try a match at each position including the position after the last character
        while (pos <= len && Match(input, pos))
        {
            // Append chars from input string before match
            result = result.Concat(input.Substring(pos, GetParenStart(0)));
            if (firstMatch)
            {
                simpleReplacement = Program.Flags.IsLiteral ||
                                    (replacement.IndexOf('$') < 0 && replacement.IndexOf('\\') < 0);
                firstMatch = false;
            }
            if (!simpleReplacement)
            {
                // Process references to captured substrings
                var maxCapture = Program.MaxParens - 1;
                simpleReplacement = true;
                for (var i = 0; i < replacement.Length; i++)
                {
                    var ch = replacement.CodePointAt(i);
                    if (ch == '\\')
                    {
                        simpleReplacement = false;
                        var index = ++i;
                        ch = replacement.CodePointAt(index);
                        if (ch == '\\' || ch == '$')
                        {
                            result = result.Concat(new UnicodeChar(ch));
                        }
                        else
                        {
                            throw new RESyntaxException("Invalid escape '" + ch + "' in replacement string");
                        }
                    }
                    else if (ch == '$')
                    {
                        simpleReplacement = false;
                        var index = ++i;
                        ch = replacement.CodePointAt(index);
                        if (!(ch >= '0' && ch <= '9'))
                        {
                            throw new RESyntaxException("$ in replacement string must be followed by a digit");
                        }
                        var n = ch - '0';
                        if (maxCapture <= 9)
                        {
                            if (maxCapture >= n)
                            {
                                var captured = GetParen(n);
                                if (captured is not null)
                                {
                                    result = result.Concat(captured);
                                }
                            }
                        }
                        else
                        {
                            while (true)
                            {
                                if (++i >= replacement.Length)
                                {
                                    break;
                                }
                                ch = replacement.CodePointAt(i);
                                if (ch >= '0' && ch <= '9')
                                {
                                    var m = (n * 10) + (ch - '0');
                                    if (m > maxCapture)
                                    {
                                        i--;
                                        break;
                                    }
                                    n = m;
                                }
                                else
                                {
                                    i--;
                                    break;
                                }
                            }
                            var captured = GetParen(n);
                            if (captured is not null)
                            {
                                result = result.Concat(captured);
                            }
                        }
                    }
                    else
                    {
                        result = result.Concat(new UnicodeChar(ch));
                    }
                }
            }
            else
            {
                // Append substitution without processing backreferences
                result = result.Concat(replacement);
            }
            // Move forward, skipping past match
            var newpos = GetParenEnd(0);
            // We always want to make progress!
            if (newpos == pos || newpos == GetParenStart(0))
            {
                if (newpos == input.Length32)
                {
                    pos = newpos;
                    break;
                }
                result = result.Concat(new UnicodeChar(input.CodePointAt(newpos)));
                newpos++;
            }
            pos = newpos;
        }
        // If no matches were found, return the input unchanged
        if (firstMatch)
        {
            return input;
        }
        result = result.Concat(input.Substring(pos, len));
        return result.Economize();
    }

    /// <summary>
    /// Replaces every match of the regular expression in a string with what a function gives
    /// for the match and its captured groups (XPath 4.0's <c>fn:replace</c> with an action).
    /// </summary>
    public UnicodeString ReplaceWith(UnicodeString input, Func<UnicodeString, UnicodeString[], UnicodeString> replacer)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (replacer is null)
        {
            throw new ArgumentNullException(nameof(replacer));
        }
        var sb = new UnicodeBuilder();
        var pos = 0;
        var len = input.Length32;
        while (pos <= len && Match(input, pos))
        {
            for (long i = pos; i < GetParenStart(0); i++)
            {
                sb.Append(input.CodePointAt(i));
            }
            var matchingSubstring = input.Substring(GetParenStart(0), GetParenEnd(0));
            var nrOfGroups = Program.MaxParens - 1;
            var groups = new UnicodeString[nrOfGroups];
            for (var i = 0; i < nrOfGroups; i++)
            {
                groups[i] = GetParen(i + 1) ?? EmptyUnicodeString.Instance;
            }
            var replacement = replacer(matchingSubstring, groups);
            sb.Append(replacement.CodePoints());
            var newpos = GetParenEnd(0);
            if (newpos == pos)
            {
                newpos++;
            }
            pos = newpos;
        }
        for (var i = pos; i < len; i++)
        {
            sb.Append(input.CodePointAt(i));
        }
        return sb.ToUnicodeString();
    }

    /// <summary>Whether the character at a position of the input is a newline.</summary>
    internal bool IsNewline(int i) => Search.CodePointAt(i) == '\n';

    /// <summary>Whether two characters are equal ignoring case.</summary>
    internal static bool EqualCaseBlind(int c1, int c2)
    {
        if (c1 == c2)
        {
            return true;
        }
        foreach (var v in CaseVariants.GetCaseVariants(c2))
        {
            if (c1 == v)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>A copy of the captured groups.</summary>
    public CapturedGroupState CaptureState() => new(CaptureStateField);

    /// <summary>Puts back captured groups saved by <see cref="CaptureState"/>.</summary>
    public void ResetState(CapturedGroupState state) => CaptureStateField = new CapturedGroupState(state);

    /// <summary>The captured groups: where each starts and ends, and whether it was captured in a lookahead.</summary>
    internal sealed class CapturedGroupState
    {
        internal int ParenCount;
        internal readonly int[] Startn;
        internal readonly int[] Endn;
        internal readonly BitArray InLookahead;

        public CapturedGroupState(int maxParens)
        {
            ParenCount = maxParens;
            Startn = new int[maxParens];
            Endn = new int[maxParens];
            for (var i = 0; i < maxParens; i++)
            {
                Startn[i] = -1;
                Endn[i] = -1;
            }
            InLookahead = new BitArray(maxParens);
        }

        public CapturedGroupState(CapturedGroupState s)
        {
            ParenCount = s.ParenCount;
            Startn = (int[])s.Startn.Clone();
            Endn = (int[])s.Endn.Clone();
            InLookahead = new BitArray(s.InLookahead);
        }
    }
}
