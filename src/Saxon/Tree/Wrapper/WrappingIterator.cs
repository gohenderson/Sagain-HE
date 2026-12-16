// Ported from net/sf/saxon/tree/wrapper/WrappingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;

namespace Sagain.Tree.Wrapper;

/// <summary>
/// Wraps each node an iterator gives with a wrapping function. (Java <c>WrappingIterator</c>.)
/// </summary>
internal class WrappingIterator : ISequenceIterator
{
    private readonly ISequenceIterator _base;
    private readonly IVirtualNode? _parent;
    private readonly IWrappingFunction _wrappingFunction;

    /// <summary>Creates the iterator.</summary>
    /// <param name="base">The nodes to wrap.</param>
    /// <param name="function">The wrapping function.</param>
    /// <param name="parent">The wrapper of the nodes' parent, or null if not known.</param>
    public WrappingIterator(ISequenceIterator @base, IWrappingFunction function, IVirtualNode? parent)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
        _wrappingFunction = function ?? throw new ArgumentNullException(nameof(function));
        _parent = parent;
    }

    /// <summary>The node last returned, or null.</summary>
    public INodeInfo? Current { get; private set; }

    /// <inheritdoc/>
    public IItem? Next()
    {
        var n = (INodeInfo?)_base.Next();
        return Current = n is null ? null : _wrappingFunction.MakeWrapper(n, _parent);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
