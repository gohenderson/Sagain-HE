// Ported from net/sf/saxon/tree/linked/LineNumberMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Tree.Linked;

/// <summary>
/// The line and column numbers of the elements of a linked tree, by sequence number, in
/// increasing order. A node with no entry of its own gets the entry after it. (Java <c>LineNumberMap</c>.)
/// </summary>
/// <remarks>
/// As in the Java, <see cref="GetColumnNumber"/> searches the whole array, not just the
/// entries made, so until <see cref="Condense"/> trims the array (when the tree is finished)
/// it can miss an entry.
/// </remarks>
public class LineNumberMap
{
    private int[] _sequenceNumbers;
    private int[] _lineNumbers;
    private int[] _columnNumbers;
    private int _allocated;

    /// <summary>An empty map.</summary>
    public LineNumberMap()
    {
        _sequenceNumbers = new int[200];
        _lineNumbers = new int[200];
        _columnNumbers = new int[200];
        _allocated = 0;
    }

    /// <summary>Records the line and column of a node; nodes must be added in sequence-number order.</summary>
    /// <param name="sequence">The node's sequence number.</param>
    /// <param name="line">The line number.</param>
    /// <param name="column">The column number.</param>
    public void SetLineAndColumn(int sequence, int line, int column)
    {
        if (_sequenceNumbers.Length <= _allocated + 1)
        {
            Array.Resize(ref _sequenceNumbers, _allocated * 2);
            Array.Resize(ref _lineNumbers, _allocated * 2);
            Array.Resize(ref _columnNumbers, _allocated * 2);
        }
        _sequenceNumbers[_allocated] = sequence;
        _lineNumbers[_allocated] = line;
        _columnNumbers[_allocated] = column;
        _allocated++;
    }

    /// <summary>The line number of a node.</summary>
    /// <param name="sequence">The node's sequence number.</param>
    public int GetLineNumber(int sequence)
    {
        var index = Array.BinarySearch(_sequenceNumbers, 0, _allocated, sequence);
        if (index < 0)
        {
            index = ~index;
            if (index > _lineNumbers.Length - 1)
            {
                index = _lineNumbers.Length - 1;
            }
        }
        return _lineNumbers[index];
    }

    /// <summary>The column number of a node.</summary>
    /// <param name="sequence">The node's sequence number.</param>
    public int GetColumnNumber(int sequence)
    {
        var index = Array.BinarySearch(_sequenceNumbers, sequence);
        if (index < 0)
        {
            index = ~index;
            if (index >= _columnNumbers.Length)
            {
                index = _columnNumbers.Length - 1;
            }
        }
        return _columnNumbers[index];
    }

    /// <summary>Trims the arrays to the entries made, once the tree is finished.</summary>
    public void Condense()
    {
        lock (_lock)
        {
            Array.Resize(ref _sequenceNumbers, _allocated);
            Array.Resize(ref _lineNumbers, _allocated);
            Array.Resize(ref _columnNumbers, _allocated);
        }
    }

    private readonly object _lock = new();
}
