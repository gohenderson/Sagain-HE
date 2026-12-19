// Ported from net/sf/saxon/tree/wrapper/WrappingFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;

namespace Sagain.Tree.Wrapper;

/// <summary>Makes a wrapper for a node. (Java <c>WrappingFunction</c>.)</summary>
internal interface IWrappingFunction
{
    /// <summary>Wraps a node.</summary>
    /// <param name="node">The node to wrap.</param>
    /// <param name="parent">The wrapper of its parent, or null if not known.</param>
    IVirtualNode MakeWrapper(INodeInfo node, IVirtualNode? parent);
}
