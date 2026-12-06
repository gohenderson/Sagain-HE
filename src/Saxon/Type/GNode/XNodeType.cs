// Ported from net/sf/saxon/type/gnode/XNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Pattern.QName;

namespace Saxon.Type.GNode;

/// <summary>
/// The base of the node types that match XML nodes (not JNodes). (Java <c>XNodeType</c>.)
/// </summary>
/// <remarks><c>getCoercionPlan</c> isn't ported yet (<c>type.coercion</c>).</remarks>
public abstract class XNodeType : GNodeType
{
    /// <summary><see cref="Om.Genre.XNode"/>.</summary>
    public override Genre Genre => Genre.XNode;

    /// <summary>This type.</summary>
    /// <param name="config">The configuration.</param>
    public override INodeTest AsXNodeTest(Configuration config) => this;

    /// <summary>The names a matching node may have.</summary>
    public abstract IQNameTest AllowedNodeNames { get; }

    /// <summary>The fingerprint a matching node of the given kind must have, or -1 if there's no single one.</summary>
    /// <param name="nodeKind">The node kind.</param>
    public virtual int GetRequiredFingerprint(int nodeKind) => -1;

    /// <summary><see cref="Type.UType.XNode"/>.</summary>
    public override UType UType => UType.XNode;

    /// <summary>True: nilled elements match.</summary>
    public override bool IsNillable => true;

    /// <inheritdoc/>
    public override Coercion.CoercionPlan? GetCoercionPlan(int version) => Coercion.XNodeCoercionPlan.Instance;
}
