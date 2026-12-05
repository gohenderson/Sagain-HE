// New in the port: Java's StringTokenizer with returnDelims, as the date, time and duration parsers use it.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Value;

/// <summary>
/// Splits a string into runs of non-delimiter characters and single delimiters, as Java's
/// <c>new StringTokenizer(s, delims, true)</c> does.
/// </summary>
internal sealed class JavaStringTokenizer
{
    private readonly string _s;
    private readonly string _delims;
    private int _pos;

    public JavaStringTokenizer(string s, string delims)
    {
        _s = s;
        _delims = delims;
    }

    public bool HasMoreTokens => _pos < _s.Length;

    /// <exception cref="InvalidOperationException">There are no more tokens (Java's <c>NoSuchElementException</c>).</exception>
    public string NextToken()
    {
        if (_pos >= _s.Length)
        {
            throw new InvalidOperationException("No more tokens");
        }
        var start = _pos;
        if (_delims.IndexOf(_s[_pos]) >= 0)
        {
            _pos++;
            return _s.Substring(start, 1);
        }
        while (_pos < _s.Length && _delims.IndexOf(_s[_pos]) < 0)
        {
            _pos++;
        }
        return _s.Substring(start, _pos - start);
    }

    /// <summary>
    /// An unsigned whole number from its ASCII digits: -1 if the string is empty or not all
    /// digits, or -2 if it doesn't fit in a long. (Java <c>DurationValue.simpleInteger</c>.)
    /// </summary>
    public static long SimpleInteger(string s)
    {
        long result = 0;
        if (s.Length == 0)
        {
            return -1;
        }
        foreach (var c in s)
        {
            if (c < '0' || c > '9')
            {
                return -1;
            }
            try
            {
                result = checked((result * 10L) + (c - '0'));
            }
            catch (OverflowException)
            {
                return -2;
            }
        }
        return result;
    }

    /// <summary>Whether the string is one or more ASCII digits (Java's <c>matches("^[0-9]+$")</c>).</summary>
    public static bool IsDigits(string s)
    {
        if (s.Length == 0)
        {
            return false;
        }
        foreach (var c in s)
        {
            if (c < '0' || c > '9')
            {
                return false;
            }
        }
        return true;
    }
}
