// Ported from net/sf/saxon/tree/linked/SystemIdMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Tree.Linked;

/// <summary>
/// The system identifiers of the nodes of a tree, by node number, stored once for each run of
/// nodes from the same external entity. Node numbers must be added in increasing order.
/// (Java <c>SystemIdMap</c>.)
/// </summary>
public class SystemIdMap
{
    private int[] _sequenceNumbers = new int[4];
    private string[] _uris = new string[4];
    private int _allocated;

    /// <summary>Sets the system identifier of a node and the nodes after it.</summary>
    /// <param name="sequence">The node number.</param>
    /// <param name="uri">The system identifier.</param>
    /// <exception cref="ArgumentException">A node before the last one set is given a different identifier.</exception>
    public void SetSystemId(int sequence, string uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (_allocated > 0)
        {
            if (uri == _uris[_allocated - 1])
            {
                return;
            }
            if (sequence <= _sequenceNumbers[_allocated - 1])
            {
                throw new ArgumentException("System IDs of nodes are immutable", nameof(sequence));
            }
        }
        if (_sequenceNumbers.Length <= _allocated + 1)
        {
            Array.Resize(ref _sequenceNumbers, _allocated * 2);
            Array.Resize(ref _uris, _allocated * 2);
        }
        _sequenceNumbers[_allocated] = sequence;
        _uris[_allocated] = uri;
        _allocated++;
    }

    /// <summary>The system identifier of a node, or null if none has been set.</summary>
    /// <param name="sequence">The node number.</param>
    public string? GetSystemId(int sequence)
    {
        if (_allocated == 0)
        {
            return null;
        }
        // could use a binary chop, but it's unlikely to make much difference
        for (var i = 1; i < _allocated; i++)
        {
            if (_sequenceNumbers[i] > sequence)
            {
                return _uris[i - 1];
            }
        }
        return _uris[_allocated - 1];
    }
}
