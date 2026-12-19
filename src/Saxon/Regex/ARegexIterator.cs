// Ported from net/sf/saxon/regex/ARegexIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Regex;

/// <summary>
/// An iterator over the matching and non-matching substrings of a string, for
/// <c>fn:analyze-string</c> (and XSLT's <c>xsl:analyze-string</c>).
/// </summary>
/// <remarks>
/// The Java turns a <c>StackOverflowError</c> during matching into error SXRE0001; .NET can't
/// catch a stack overflow, so the port doesn't try.
/// </remarks>
internal sealed class ARegexIterator : IRegexIterator, ILastPositionFinder
{
    private readonly UnicodeString _theString;
    private readonly UnicodeString _regex;
    private readonly REMatcher _matcher;
    private UnicodeString? _current;
    private UnicodeString? _nextSubstring;
    private int _prevEnd;
    private Dictionary<int, int>? _nestingTable;
    private bool _skip;

    internal ARegexIterator(UnicodeString str, UnicodeString regex, REMatcher matcher)
    {
        _theString = str ?? throw new ArgumentNullException(nameof(str));
        _regex = regex ?? throw new ArgumentNullException(nameof(regex));
        _matcher = matcher ?? throw new ArgumentNullException(nameof(matcher));
    }

    /// <inheritdoc/>
    public bool SupportsGetLength => true;

    /// <inheritdoc/>
    public int GetLength()
    {
        var another = new ARegexIterator(_theString, _regex, new REMatcher(_matcher.Program));
        var n = 0;
        while (another.Next() is not null)
        {
            n++;
        }
        return n;
    }

    /// <inheritdoc/>
    public StringValue? Next()
    {
        if (_nextSubstring is null && _prevEnd >= 0)
        {
            // we've returned a match (or we're at the start), so find the next match
            var searchStart = _prevEnd;
            if (_skip)
            {
                // previous match was zero-length
                searchStart++;
                if (searchStart >= _theString.Length)
                {
                    if (_prevEnd < _theString.Length)
                    {
                        _current = _theString.Substring(_prevEnd);
                        _nextSubstring = null;
                    }
                    else
                    {
                        _current = null;
                        _prevEnd = -1;
                        return null;
                    }
                }
            }
            if (_matcher.Match(_theString, searchStart))
            {
                var start = _matcher.GetParenStart(0);
                var end = _matcher.GetParenEnd(0);
                _skip = start == end;
                if (_prevEnd == start)
                {
                    // there's no intervening non-matching string to return
                    _nextSubstring = null;
                    _current = _theString.Substring(start, end);
                    _prevEnd = end;
                }
                else
                {
                    // return the non-matching substring first
                    _current = _theString.Substring(_prevEnd, start);
                    _nextSubstring = _theString.Substring(start, end);
                }
            }
            else
            {
                // there are no more regex matches, we must return the final non-matching text if any
                if (_prevEnd < _theString.Length)
                {
                    _current = _theString.Substring(_prevEnd);
                    _nextSubstring = null;
                }
                else
                {
                    // this really is the end...
                    _current = null;
                    _prevEnd = -1;
                    return null;
                }
                _prevEnd = -1;
            }
        }
        else
        {
            // we've returned a non-match, so now return the match that follows it, if there is one
            if (_prevEnd >= 0)
            {
                _current = _nextSubstring;
                _nextSubstring = null;
                _prevEnd = _matcher.GetParenEnd(0);
            }
            else
            {
                _current = null;
                return null;
            }
        }
        return new StringValue(_current!);
    }

    IItem? ISequenceIterator.Next() => Next();

    /// <inheritdoc/>
    public bool IsMatching => _nextSubstring is null && _prevEnd >= 0;

    /// <inheritdoc/>
    public UnicodeString? GetRegexGroup(int number)
    {
        if (!IsMatching)
        {
            return null;
        }
        if (number >= _matcher.ParenCount || number < 0)
        {
            return EmptyUnicodeString.Instance;
        }
        return _matcher.GetParen(number) ?? EmptyUnicodeString.Instance;
    }

    /// <inheritdoc/>
    public int NumberOfGroups => _matcher.ParenCount;

    private sealed class GroupAction(int groupNr, Action action)
    {
        public int GroupNr { get; } = groupNr;

        public Action Action { get; } = action;
    }

    private static List<GroupAction> ActionsAt(Dictionary<int, List<GroupAction>> actions, int position)
    {
        if (!actions.TryGetValue(position, out var list))
        {
            list = new List<GroupAction>(4);
            actions[position] = list;
        }
        return list;
    }

    /// <inheritdoc/>
    public void ProcessMatchingSubstring(IRegexMatchHandler action)
    {
        if (action is null)
        {
            throw new ArgumentNullException(nameof(action));
        }
        var handler = action;
        var current = _current!;
        var c = _matcher.ParenCount - 1;
        if (c == 0)
        {
            handler.Characters(current);
            return;
        }
        // A map from positions in the string to lists of actions: to start or end a particular group.
        var actions = new Dictionary<int, List<GroupAction>>(c);
        var lengthOfMatch = _matcher.GetParenEnd(0) - _matcher.GetParenStart(0);
        for (var i = 1; i <= c; i++)
        {
            var groupNr = i;
            var start = _matcher.GetParenStart(i) - _matcher.GetParenStart(0);
            if (_matcher.GetParenEnd(i) > _matcher.GetParenEnd(0))
            {
                // The captured group is beyond the actual matching string, implying it was captured by lookahead.
                // So we need to output a lookahead-group as the last thing before the end-match
                var e = ActionsAt(actions, lengthOfMatch);
                var position = _matcher.GetParenStart(i);
                var value = _matcher.Search.Substring(position, _matcher.GetParenEnd(i));
                e.Add(new GroupAction(groupNr, () => handler.OnLookaheadGroup(groupNr, position + 1, value)));
            }
            else if (start != -1)
            {
                var end = _matcher.GetParenEnd(i) - _matcher.GetParenStart(0);
                if (start < end)
                {
                    // Add the start action after all other actions on the list for the same position
                    ActionsAt(actions, start).Add(new GroupAction(groupNr, () => handler.OnGroupStart(groupNr)));
                    // Add the end action before all other actions on the list for the same position
                    ActionsAt(actions, end).Add(new GroupAction(groupNr, () => handler.OnGroupEnd(groupNr)));
                }
                else
                {
                    // zero-length group (start==end). The information available isn't sufficient
                    // to determine the nesting of groups: match("a", "(a(b?))") and
                    // match("a", "(a)(b?)") both give the same result for group 2 (start=1,
                    // end=1). So we need to go back to the original regex to determine the nesting.
                    _nestingTable ??= ComputeNestingTable(_regex);
                    var parentGroup = _nestingTable.TryGetValue(i, out var parent) ? parent : int.MaxValue;
                    // insert the start and end events immediately before the end event for the parent group,
                    // if present; otherwise after all existing events for this position
                    if (!actions.TryGetValue(start, out var s))
                    {
                        s = new List<GroupAction>(4);
                        actions[start] = s;
                        s.Add(new GroupAction(groupNr, () => handler.OnGroupStart(groupNr)));
                        s.Add(new GroupAction(groupNr, () => handler.OnGroupEnd(groupNr)));
                    }
                    else
                    {
                        var pos = s.Count;
                        for (var e = 0; e < s.Count; e++)
                        {
                            if (s[e].GroupNr == parentGroup)
                            {
                                pos = e;
                                break;
                            }
                        }
                        s.Insert(pos, new GroupAction(groupNr, () => handler.OnGroupEnd(groupNr)));
                        s.Insert(pos, new GroupAction(groupNr, () => handler.OnGroupStart(groupNr)));
                    }
                }
            }
        }
        var tb = TwineBuilder.Make(256);
        for (var i = 0; i < current.Length + 1; i++)
        {
            if (actions.TryGetValue((int)i, out var events))
            {
                if (!tb.IsEmpty)
                {
                    handler.Characters(tb.ToUnicodeString());
                    tb = TwineBuilder.Make(256);
                }
                foreach (var groupAction in events)
                {
                    groupAction.Action();
                }
            }
            if (i < current.Length)
            {
                tb = tb.Append(current.CodePointAt(i));
            }
        }
        if (!tb.IsEmpty)
        {
            handler.Characters(tb.ToUnicodeString());
        }
    }

    /// <summary>
    /// For each capturing group of a regular expression, the group that immediately contains
    /// it (0 for none). See Saxon bug 3211.
    /// </summary>
    public static Dictionary<int, int> ComputeNestingTable(UnicodeString regex)
    {
        if (regex is null)
        {
            throw new ArgumentNullException(nameof(regex));
        }
        var nestingTable = new Dictionary<int, int>(16);
        var stack = new int[regex.Length32];
        var tos = 0;
        var captureStack = new bool[regex.Length32];
        var captureTos = 0;
        var group = 1;
        var inBrackets = 0;
        stack[tos++] = 0;
        for (var i = 0; i < regex.Length; i++)
        {
            var ch = regex.CodePointAt(i);
            if (ch == '\\')
            {
                i++;
            }
            else if (ch == '[')
            {
                inBrackets++;
            }
            else if (ch == ']')
            {
                inBrackets--;
            }
            else if (ch == '(' && inBrackets == 0)
            {
                var capture = regex.CodePointAt(i + 1) != '?';
                captureStack[captureTos++] = capture;
                if (capture)
                {
                    nestingTable[group] = stack[tos - 1];
                    stack[tos++] = group++;
                }
            }
            else if (ch == ')' && inBrackets == 0)
            {
                var capture = captureStack[--captureTos];
                if (capture)
                {
                    tos--;
                }
            }
        }
        return nestingTable;
    }

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }
}
