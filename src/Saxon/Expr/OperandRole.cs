// Ported from net/sf/saxon/expr/OperandRole.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// The role an operand plays in its parent expression: whether it is evaluated with a new
/// focus, whether it may be evaluated repeatedly, how its value is used, and the type it must
/// have.
/// </summary>
/// <remarks>
/// Not yet ported: <c>FLWOR_TUPLE_CONSTRAINED</c> and <c>PATTERN</c>, which come with FLWOR
/// expressions and patterns.
/// </remarks>
public sealed class OperandRole
{
#pragma warning disable CS1591 // The flags and roles are as their names say.
    public const int SetsNewFocus = 1;
    public const int UsesNewFocus = 2;
    public const int HigherOrder = 4;
    public const int InChoiceGroup = 8;
    public const int ConstrainedClass = 16;

    /// <summary>Set only where <see cref="HigherOrder"/> would otherwise mean repeated evaluation.</summary>
    public const int Singleton = 32;
    public const int HasSpecialFocusRules = 64;

    public static readonly OperandRole SameFocusAction = new(0, OperandUsage.Transmission, SequenceType.AnySequence);
    public static readonly OperandRole FocusControllingSelect = new(SetsNewFocus, OperandUsage.Inspection, SequenceType.AnySequence);
    public static readonly OperandRole FocusControlledAction = new(UsesNewFocus | HigherOrder, OperandUsage.Transmission, SequenceType.AnySequence);
    public static readonly OperandRole Inspect = new(0, OperandUsage.Inspection, SequenceType.AnySequence);
    public static readonly OperandRole Absorb = new(0, OperandUsage.Absorption, SequenceType.AnySequence);
    public static readonly OperandRole RepeatInspect = new(HigherOrder, OperandUsage.Inspection, SequenceType.AnySequence);
    public static readonly OperandRole Navigate = new(0, OperandUsage.Navigation, SequenceType.AnySequence);
    public static readonly OperandRole RepeatNavigate = new(HigherOrder, OperandUsage.Navigation, SequenceType.AnySequence);
    public static readonly OperandRole SingleAtomic = new(0, OperandUsage.Absorption, SequenceType.SingleAtomic);
    public static readonly OperandRole AtomicSequence = new(0, OperandUsage.Absorption, SequenceType.AtomicSequence);
    public static readonly OperandRole ConstrainedSingleAtomic = new(ConstrainedClass, OperandUsage.Absorption, SequenceType.SingleAtomic);
    public static readonly OperandRole ConstrainedAtomicSequence = new(ConstrainedClass, OperandUsage.Absorption, SequenceType.AtomicSequence);
    public static readonly OperandRole NewFocusAtomic = new(UsesNewFocus | HigherOrder, OperandUsage.Absorption, SequenceType.AtomicSequence);

    /// <summary>A pattern evaluated against each item of a new focus.</summary>
    public static readonly OperandRole Pattern = new(UsesNewFocus | HigherOrder | ConstrainedClass, OperandUsage.Absorption,
                                                     SequenceType.AtomicSequence, expr => expr is Saxon.Pattern.MatchPattern);
    public static readonly OperandRole FlworTupleConstrained = new(HigherOrder | ConstrainedClass, OperandUsage.Navigation,
        SequenceType.AnySequence, expr => expr is Flwor.TupleExpression);
#pragma warning restore CS1591

    /// <summary>A role.</summary>
    /// <param name="properties">The flags.</param>
    /// <param name="usage">How the operand's value is used.</param>
    public OperandRole(int properties, OperandUsage usage)
        : this(properties, usage, SequenceType.AnySequence)
    {
    }

    /// <summary>A role with a required type.</summary>
    /// <param name="properties">The flags.</param>
    /// <param name="usage">How the operand's value is used.</param>
    /// <param name="requiredType">The type the operand must have.</param>
    /// <param name="constraint">For a constrained class, a test the operand's expression must pass, or null.</param>
    public OperandRole(int properties, OperandUsage usage, SequenceType requiredType, Func<Expression, bool>? constraint = null)
    {
        Properties = properties;
        Usage = usage;
        RequiredType = requiredType;
        Constraint = constraint;
    }

    /// <summary>The flags.</summary>
    public int Properties { get; }

    /// <summary>How the operand's value is used.</summary>
    public OperandUsage Usage { get; }

    /// <summary>The type the operand must have.</summary>
    public SequenceType RequiredType { get; }

    /// <summary>For a constrained class, a test the operand's expression must pass, or null.</summary>
    public Func<Expression, bool>? Constraint { get; set; }

    /// <summary>This role with a constraint.</summary>
    /// <param name="constraint">The constraint.</param>
    public OperandRole WithConstraint(Func<Expression, bool> constraint) => new(Properties, Usage, RequiredType, constraint);

    /// <summary>This role, constrained to its expression's class.</summary>
    public OperandRole WithConstrainedClass() => new(Properties | ConstrainedClass, Usage, RequiredType, Constraint);

    /// <summary>Whether the operand sets the focus for other operands.</summary>
    public bool IsSettingNewFocus => (Properties & SetsNewFocus) != 0;

    /// <summary>Whether the operand is evaluated with the same focus as its parent.</summary>
    public bool HasSameFocus => (Properties & (UsesNewFocus | HasSpecialFocusRules)) == 0;

    /// <summary>Whether the operand has special rules for its focus.</summary>
    public bool IsWithSpecialFocusRules => (Properties & HasSpecialFocusRules) != 0;

    /// <summary>Whether the operand is evaluated in a higher-order way (for example once per item).</summary>
    public bool IsHigherOrder => (Properties & HigherOrder) != 0;

    /// <summary>Whether the operand may be evaluated more than once per evaluation of its parent.</summary>
    public bool IsEvaluatedRepeatedly => (Properties & HigherOrder) != 0 && (Properties & Singleton) == 0;

    /// <summary>Whether the operand's expression is constrained to a class.</summary>
    public bool IsConstrainedClass => (Properties & ConstrainedClass) != 0;

    /// <summary>Whether the operand is one of a choice of operands, only one of which is evaluated.</summary>
    public bool IsInChoiceGroup => (Properties & InChoiceGroup) != 0;

    /// <summary>
    /// The usage that follows from an operand's type: inspection for function types, absorption
    /// for plain types, otherwise navigation.
    /// </summary>
    /// <param name="type">The type.</param>
    public static OperandUsage GetTypeDeterminedUsage(IItemType type) => type switch
    {
        IFunctionItemType => OperandUsage.Inspection,
        IPlainType => OperandUsage.Absorption,
        _ => OperandUsage.Navigation,
    };

    /// <summary>This role with a flag set or cleared.</summary>
    /// <param name="property">The flag.</param>
    /// <param name="on">Whether to set it.</param>
    public OperandRole ModifyProperty(int property, bool on) =>
        new(on ? (Properties | property) : (Properties & ~property), Usage, RequiredType);

    /// <summary>This role with another usage.</summary>
    /// <param name="usage">The usage.</param>
    public OperandRole WithUsage(OperandUsage usage) => new(Properties, usage, RequiredType);
}
