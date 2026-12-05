// Ported from net/sf/saxon/tree/util/DocumentNumberAllocator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Tree.Util;

/// <summary>
/// Hands out document numbers, which identify the trees a configuration builds and order
/// nodes in different trees. Thread-safe. (Java <c>DocumentNumberAllocator</c>.)
/// </summary>
public class DocumentNumberAllocator
{
    private readonly object _lock = new();
    private long _nextDocumentNumber;
    private long _nextStreamedDocumentNumber = -2; // -1 is special

    /// <summary>The next document number: 0, 1, 2 and so on.</summary>
    public long AllocateDocumentNumber()
    {
        lock (_lock)
        {
            return _nextDocumentNumber++;
        }
    }

    /// <summary>
    /// The next document number for a streamed document: -2, -3, -4 and so on (-1 is kept
    /// for a special meaning).
    /// </summary>
    public long AllocateStreamedDocumentNumber()
    {
        lock (_lock)
        {
            return _nextStreamedDocumentNumber--;
        }
    }
}
