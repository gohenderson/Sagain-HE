// Ported from net/sf/saxon/expr/sort/EmptyIntIterator.java and
// net/sf/saxon/z/IntEmptySet.java (EmptyIntIterator) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Z;

namespace Sagain.Expr.Sort;

/// <summary>An iterator over no ints.</summary>
internal sealed class EmptyIntIterator : IIntIterator
{
    private EmptyIntIterator()
    {
    }

    /// <summary>The single instance (Java: <c>getInstance()</c>).</summary>
    public static EmptyIntIterator Instance { get; } = new();

    /// <inheritdoc/>
    public bool HasNext() => false;

    /// <inheritdoc/>
    public int Next() => 0;
}
