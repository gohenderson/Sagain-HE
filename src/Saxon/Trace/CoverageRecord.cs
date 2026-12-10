// Ported from net/sf/saxon/trace/CoverageRecord.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Trace;

/// <summary>How often each traceable line of a module was executed, for <see cref="CoverageTraceListener"/>.</summary>
public class CoverageRecord
{
    private readonly Dictionary<int, int> _coverage = [];

    /// <summary>Records a line that can be executed, not yet covered.</summary>
    /// <param name="line">The line number.</param>
    internal void AddLocation(int line)
    {
        if (!_coverage.ContainsKey(line))
        {
            _coverage[line] = 0;
        }
    }

    /// <summary>How often a line was executed.</summary>
    /// <param name="line">The line number.</param>
    internal int GetCover(int line) => _coverage.TryGetValue(line, out var count) ? count : 0;

    /// <summary>Counts an execution of a line.</summary>
    /// <param name="line">The line number.</param>
    internal void AddCover(int line) => _coverage[line] = GetCover(line) + 1;

    /// <summary>The lines recorded, in order.</summary>
    internal List<int> CoveredLines()
    {
        var result = new List<int>(_coverage.Keys);
        result.Sort();
        return result;
    }
}
