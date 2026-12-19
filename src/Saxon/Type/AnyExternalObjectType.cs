// Ported from net/sf/saxon/type/AnyExternalObjectType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type.Coercion;

namespace Sagain.Type;

/// <summary>The type of all external objects (items wrapping .NET objects).</summary>
internal class AnyExternalObjectType : IItemType
{
    /// <summary>Makes the type; only subclasses make others.</summary>
    protected AnyExternalObjectType()
    {
    }

    /// <summary>The type of all external objects.</summary>
    public static AnyExternalObjectType Instance { get; } = new();

    /// <inheritdoc/>
    public bool IsAtomicType => false;

    /// <summary>Whether a value is an external object.</summary>
    /// <param name="item">The item.</param>
    public virtual bool Matches(IItem item) =>
        (item ?? throw new ArgumentNullException(nameof(item))).Genre == Genre.External;

    /// <inheritdoc/>
    public virtual bool IsPlainType => false;

    /// <inheritdoc/>
    public int PrimitiveType => -1;

    /// <inheritdoc/>
    public string BasicAlphaCode => "X";

    /// <inheritdoc/>
    public virtual IItemType PrimitiveItemType => this;

    /// <inheritdoc/>
    public UType UType => UType.Extension;

    /// <summary>An external object atomizes to its string value, an <c>xs:string</c>.</summary>
    public IPlainType AtomizedItemType => BuiltInAtomicType.String;

    /// <inheritdoc/>
    public bool IsAtomizable => true;

    /// <inheritdoc/>
    public Genre Genre => Genre.External;

    /// <inheritdoc/>
    public double DefaultPriority => -1;

    /// <inheritdoc/>
    public double NormalizedDefaultPriority => (DefaultPriority + 1) / 2;

    /// <inheritdoc/>
    public CoercionPlan? GetCoercionPlan(int version) => ItemCheckingPlan.Instance;

    /// <inheritdoc/>
    public string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    public string ToExportString() => ToString();

    /// <inheritdoc/>
    public IItemType NormalizeItemType() => this;

    /// <summary>The type's name: that of the type of all .NET objects (the Java has no name for
    /// it, and shows its object identity).</summary>
    public override string ToString() => "Q{" + Lib.NamespaceConstant.DotNetType + "}System.Object";
}
