// Ported from net/sf/saxon/type/gnode/AnyGNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;

namespace Sagain.Type.GNode;

/// <summary>
/// The type <c>gnode()</c>, which every node matches, XML or JSON. (Java <c>AnyGNodeType</c>.)
/// </summary>
/// <remarks>The Java's <c>asChoiceItemType</c> is <see cref="ChoiceItemType.AsChoice"/>.</remarks>
internal sealed class AnyGNodeType : GNodeType
{
    private AnyGNodeType()
    {
    }

    /// <summary>The only instance. (Java <c>getInstance()</c>.)</summary>
    public static AnyGNodeType Instance { get; } = new();

    /// <summary><see cref="Type.UType.GNode"/>.</summary>
    public override UType UType => UType.GNode;

    /// <summary><see cref="AnyXNodeType"/>: the XML nodes.</summary>
    /// <param name="config">The configuration.</param>
    public override INodeTest AsXNodeTest(Configuration config) => AnyXNodeType.Instance;

    /// <summary>Whether the item is a node.</summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item) => item is IGNode;

    /// <summary>-0.5.</summary>
    public override double DefaultPriority => -0.5;

    /// <summary>"gnode()".</summary>
    public override string ToString() => "gnode()";

    /// <summary>"G".</summary>
    public override string BasicAlphaCode => "G";

    /// <summary>True.</summary>
    public override bool IsNillable => true;
}
