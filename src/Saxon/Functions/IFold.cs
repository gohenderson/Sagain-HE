// Ported from net/sf/saxon/functions/Fold.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Functions;

/// <summary>An operation that computes a value by processing the items of a sequence in turn.</summary>
internal interface IFold
{
    /// <summary>Processes one item.</summary>
    /// <param name="item">The item.</param>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    void ProcessItem(IItem item);

    /// <summary>Whether the result is known, so that no more items need be processed.</summary>
    bool IsFinished { get; }

    /// <summary>The result.</summary>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    ISequence Result();
}
