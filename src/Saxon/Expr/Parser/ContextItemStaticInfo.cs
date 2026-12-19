// Ported from net/sf/saxon/expr/parser/ContextItemStaticInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Parser;

/// <summary>
/// What is known statically about the context item: its type, whether it may be absent, and
/// whether it is known to have no parent.
/// </summary>
/// <remarks>The streaming postures (<c>setContextPostureStriding</c> and so on) do nothing in HE and aren't ported.</remarks>
internal class ContextItemStaticInfo
{
    /// <summary>An item of a type, which must be present.</summary>
    /// <param name="itemType">The type.</param>
    public ContextItemStaticInfo(IItemType itemType)
        : this(itemType, Optionality.Required)
    {
    }

    /// <summary>An item of a type.</summary>
    /// <param name="itemType">The type.</param>
    /// <param name="status">Whether it must be present.</param>
    public ContextItemStaticInfo(IItemType itemType, Optionality status)
        : this(SequenceType.MakeSequenceType(itemType, StaticProperty.ExactlyOne), status)
    {
    }

    /// <summary>A context value of a sequence type.</summary>
    /// <param name="sequenceType">The type.</param>
    /// <param name="status">Whether it must be present.</param>
    public ContextItemStaticInfo(SequenceType sequenceType, Optionality status)
    {
        SequenceType = sequenceType ?? throw new ArgumentNullException(nameof(sequenceType));
        Optionality = status;
    }

    /// <summary>A context value of a sequence type, perhaps known to have no parent.</summary>
    /// <param name="sequenceType">The type.</param>
    /// <param name="status">Whether it must be present.</param>
    /// <param name="parentless">Whether it's known to have no parent.</param>
    protected ContextItemStaticInfo(SequenceType sequenceType, Optionality status, bool parentless)
        : this(sequenceType, status)
    {
        IsParentless = parentless;
    }

    /// <summary>Any item, which may be absent (Java <c>DEFAULT</c>).</summary>
    public static ContextItemStaticInfo Default { get; } = new(AnyItemType.Instance, Optionality.Optional);

    /// <summary>No context item (Java <c>ABSENT</c>).</summary>
    public static ContextItemStaticInfo Absent { get; } = new(ErrorType.Instance, Optionality.Prohibited);

    /// <summary>The context value's sequence type.</summary>
    protected SequenceType SequenceType { get; }

    /// <summary>The same, but possibly absent.</summary>
    public ContextItemStaticInfo WithStatusUnknown() => new(SequenceType, Optionality.Optional, IsParentless);

    /// <summary>This, with the expression that sets the context.</summary>
    /// <param name="setter">The expression.</param>
    public ContextItemStaticInfo WithContextSetter(Expression setter)
    {
        ContextSettingExpression = setter;
        return this;
    }

    /// <summary>The expression that sets the context, or null.</summary>
    public Expression? ContextSettingExpression { get; set; }

    /// <summary>The context item's type.</summary>
    public IItemType ItemType => SequenceType.PrimaryType;

    /// <summary>The context item's type, as a <see cref="UType"/>.</summary>
    public UType ContextItemUType => ItemType.UType;

    /// <summary>The context value's cardinality.</summary>
    public int Cardinality => SequenceType.Cardinality;

    /// <summary>Whether the context item must be present.</summary>
    public Optionality Optionality { get; }

    /// <summary>Whether the streamability rules are strict (never, in HE).</summary>
    public virtual bool IsStrictStreamabilityRules => false;

    /// <summary>Whether the context item is known to have no parent.</summary>
    public bool IsParentless { get; set; }
}
