// Ported from net/sf/saxon/event/BuilderMonitor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Event;

/// <summary>
/// A filter in front of a tree builder that can remember the node built from the next event
/// of a given kind, so the caller can find the node it has just made. (Java
/// <c>BuilderMonitor</c>.)
/// </summary>
internal abstract class BuilderMonitor : ProxyReceiver
{
    /// <summary>A monitor in front of a builder.</summary>
    /// <param name="next">The builder.</param>
    protected BuilderMonitor(IReceiver next)
        : base(next)
    {
    }

    /// <summary>Asks to remember the node made by the next event of a kind.</summary>
    /// <param name="nodeKind">The node kind, such as <see cref="Type.SaxonType.Element"/>.</param>
    public abstract void MarkNextNode(int nodeKind);

    /// <summary>The node remembered, or null.</summary>
    public abstract INodeInfo? MarkedNode { get; }
}
