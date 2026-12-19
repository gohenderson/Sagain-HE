// Ported from net/sf/saxon/type/gnode/AnyXNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.QName;

namespace Sagain.Type.GNode;

/// <summary>The type <c>node()</c>, which every XML node matches. (Java <c>AnyXNodeType</c>.)</summary>
/// <remarks>The Java's <c>asChoiceItemType</c> is <see cref="ChoiceItemType.AsChoice"/>.</remarks>
internal sealed class AnyXNodeType : XNodeType
{
    private AnyXNodeType()
    {
    }

    /// <summary>The only instance. (Java <c>getInstance()</c>.)</summary>
    public static AnyXNodeType Instance { get; } = new();

    /// <summary>Any name.</summary>
    public override IQNameTest AllowedNodeNames => AnyQNameTest.Instance;

    /// <summary>Whether the item is an XML node.</summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item) => item is INodeInfo;

    /// <summary>"N".</summary>
    public override string BasicAlphaCode => "N";

    /// <summary><see cref="Type.UType.XNode"/>.</summary>
    public override UType UType => UType.XNode;

    /// <summary>-0.5.</summary>
    public override double DefaultPriority => -0.5;

    /// <summary>"node()".</summary>
    public override string ToString() => "node()";
}
