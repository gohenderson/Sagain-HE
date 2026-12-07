// Ported from net/sf/saxon/regex/History.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Z;

namespace Saxon.Regex;

/// <summary>
/// The zero-length matches a matcher has already tried, per operation and position, so a
/// repetition doesn't loop on them.
/// </summary>
internal sealed class History
{
    private readonly Dictionary<Operation, IntSet> _zeroLengthMatches = [];

    /// <summary>Records a zero-length match of an operation at a position; true if it was already recorded.</summary>
    public bool IsDuplicateZeroLengthMatch(Operation op, int position)
    {
        if (!_zeroLengthMatches.TryGetValue(op, out var positions))
        {
            positions = new IntHashSet(position);
            positions.Add(position);
            _zeroLengthMatches[op] = positions;
            return false;
        }
        // true if the position was already present in the list
        return !positions.Add(position);
    }
}
