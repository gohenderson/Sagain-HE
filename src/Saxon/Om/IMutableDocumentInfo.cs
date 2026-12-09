// Ported from net/sf/saxon/om/MutableDocumentInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// The document of a tree that can be changed: its indexes can be dropped after a change.
/// (Java <c>MutableDocumentInfo</c>.)
/// </summary>
public interface IMutableDocumentInfo
{
    /// <summary>Drops the indexes (of IDs and of elements by name), to be rebuilt when next needed.</summary>
    void ResetIndexes();
}
