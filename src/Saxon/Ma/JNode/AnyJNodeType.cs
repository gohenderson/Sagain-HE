// Ported from net/sf/saxon/ma/jnode/AnyJNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Ma.JNode;

/// <summary>The type <c>jnode()</c>, which every JNode matches. (Java <c>AnyJNodeType</c>.)</summary>
/// <remarks>
/// JNodes aren't ported, so the Java's <c>item instanceof JNode</c> is a node that isn't an
/// XML node (<see cref="INodeInfo"/>).
/// </remarks>
internal sealed class AnyJNodeType : JNodeType
{
    private AnyJNodeType()
    {
    }

    /// <summary>The only instance. (Java <c>getInstance()</c>.)</summary>
    public static AnyJNodeType Instance { get; } = new();

    /// <summary>-0.5.</summary>
    public override double DefaultPriority => -0.5;

    /// <summary>Whether the item is a JNode.</summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item) => item is IGNode and not INodeInfo;

    /// <summary>"jnode()".</summary>
    public override string ToString() => "jnode()";

    /// <summary>True.</summary>
    public override bool IsNillable => true;
}
