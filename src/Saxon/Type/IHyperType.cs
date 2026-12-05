// Ported from net/sf/saxon/type/HyperType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>A type that is both an item type and a schema type, or a union of either.</summary>
public interface IHyperType
{
    /// <summary>Whether values of the type depend on in-scope namespaces (xs:QName and xs:NOTATION do).</summary>
    bool IsNamespaceSensitive { get; }
}
