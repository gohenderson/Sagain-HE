// Ported from net/sf/saxon/regex/ATokenIterator40.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Regex;

/// <summary>
/// XPath 4.0's <c>fn:tokenize</c>: the substrings between the matches, where a regular
/// expression may match a zero-length string. (The Java turns a stack overflow into SXRE0001;
/// .NET can't catch one.)
/// </summary>
internal sealed class ATokenIterator40(UnicodeString str, REMatcher matcher) : IAtomicIterator
{
    private readonly UnicodeString _theString = str ?? throw new ArgumentNullException(nameof(str));
    private readonly REMatcher _matcher = matcher ?? throw new ArgumentNullException(nameof(matcher));
    private UnicodeString? _current;
    private UnicodeString? _nextSubstring;
    private int _prevEnd;
    private bool _skip;
    private bool _atStart = true;
    private bool _finished;
    private bool _prevMatch;
    private bool _prevMatchZeroLength;

    public AtomicValue? Next()
    {
        if (_finished)
        {
            return null;
        }
        while (true)
        {
            var first = _atStart;
            var candidate = Next0();
            _atStart = false;
            if (candidate is null)
            {
                _finished = true;
                if (_prevMatch && !_prevMatchZeroLength)
                {
                    // If the last thing is a non-zero length matching token, insert a zero-length non-match
                    return StringValue.EmptyString;
                }
                return null;
            }
            if (IsMatching)
            {
                var prevMatch0 = _prevMatch;
                _prevMatch = true;
                _prevMatchZeroLength = _current!.IsEmpty;
                if (first && !_current.IsEmpty)
                {
                    // If the first thing is a non-zero length matching token, insert a zero-length non-match
                    return StringValue.EmptyString;
                }
                if (prevMatch0)
                {
                    // Between two consecutive matches, insert a zero-length non-match
                    return StringValue.EmptyString;
                }
            }
            else
            {
                _prevMatch = false;
                return candidate;
            }
        }
    }

    IItem? ISequenceIterator.Next() => Next();

    private StringValue? Next0()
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

    private bool IsMatching => _nextSubstring is null && _prevEnd >= 0;

    public void Dispose()
    {
    }
}
