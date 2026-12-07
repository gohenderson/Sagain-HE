// Ported from net/sf/saxon/z/IntSingletonIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>An iterator over a single int.</summary>
public sealed class IntSingletonIterator(int value) : IIntIterator
{
    private bool _gone;

    /// <inheritdoc/>
    public bool HasNext() => !_gone;

    /// <inheritdoc/>
    public int Next()
    {
        _gone = true;
        return value;
    }
}
