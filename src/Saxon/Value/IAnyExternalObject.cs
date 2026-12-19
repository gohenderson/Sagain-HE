// Ported from net/sf/saxon/value/AnyExternalObject.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An external object: an item that wraps an object of the host language (here, any .NET object).</summary>
internal interface IAnyExternalObject : IItem
{
    /// <summary>The wrapped object.</summary>
    object WrappedObject { get; }

    /// <summary>The item type of the external object.</summary>
    /// <param name="th">The type hierarchy.</param>
    IItemType GetItemType(TypeHierarchy th);
}
