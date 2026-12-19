// Ported from net/sf/saxon/ma/jnode/JNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Ma.JNode;

/// <summary>
/// The base of the types that match JNodes, the nodes of XPath 4.0's JSON trees. (Java
/// <c>JNodeType</c>.)
/// </summary>
/// <remarks>
/// In part: JNodes themselves aren't ported, so this is here for the type hierarchy (the child
/// axis from a <c>gnode()</c> can reach a JNode). <c>getCoercionPlan</c> (Java
/// <c>JNodeCoercionPlan</c>) isn't ported.
/// </remarks>
internal abstract class JNodeType : GNodeType
{
    /// <summary>The type of the node's value: <c>item()*</c>.</summary>
    public virtual Value.SequenceType ValueType => Value.SequenceType.AnySequence;

    /// <summary><see cref="Om.Genre.JNode"/>.</summary>
    public override Genre Genre => Genre.JNode;

    /// <summary><see cref="AnyJNodeType"/>.</summary>
    public override IItemType PrimitiveItemType => AnyJNodeType.Instance;

    /// <summary><see cref="SaxonType.JNode"/>.</summary>
    public override int PrimitiveType => SaxonType.JNode;

    /// <summary><see cref="Type.UType.JNode"/>.</summary>
    public override UType UType => UType.JNode;

    /// <summary>0.</summary>
    public override double DefaultPriority => 0;

    /// <summary>"J".</summary>
    public override string BasicAlphaCode => "J";

    /// <summary><see cref="ErrorType"/>: no XML node is a JNode.</summary>
    /// <param name="config">The configuration.</param>
    public override INodeTest AsXNodeTest(Configuration config) => ErrorType.Instance;
}
