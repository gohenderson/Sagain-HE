// Ported from net/sf/saxon/z/IntStepIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>An iterator over ints from a start, by a step (up or down), up to a limit (inclusive).</summary>
public sealed class IntStepIterator(int start, int step, int limit) : IIntIterator
{
    private int _current = start;

    /// <inheritdoc/>
    public bool HasNext() => step > 0 ? _current <= limit : _current >= limit;

    /// <inheritdoc/>
    public int Next()
    {
        var n = _current;
        _current += step;
        return n;
    }
}
