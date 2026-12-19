// Ported from net/sf/saxon/regex/ATokenIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Regex;

/// <summary>An iterator over the substrings between the matches of a regular expression (<c>fn:tokenize</c>).</summary>
internal sealed class ATokenIterator(UnicodeString input, REMatcher matcher) : IAtomicIterator
{
    private int _prevEnd;

    public AtomicValue? Next()
    {
        if (_prevEnd < 0)
        {
            return null;
        }
        StringValue current;
        if (matcher.Match(input, _prevEnd))
        {
            var start = matcher.GetParenStart(0);
            current = new StringValue(input.Substring(_prevEnd, start));
            _prevEnd = matcher.GetParenEnd(0);
        }
        else
        {
            current = new StringValue(input.Substring(_prevEnd));
            _prevEnd = -1;
        }
        return current;
    }

    IItem? ISequenceIterator.Next() => Next();

    public void Dispose()
    {
    }
}
