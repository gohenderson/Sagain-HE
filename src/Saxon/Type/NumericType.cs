// Ported from net/sf/saxon/type/NumericType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>
/// In part: the built-in union type <c>xs:numeric</c>, the union of <c>xs:double</c>,
/// <c>xs:float</c> and <c>xs:decimal</c>.
/// </summary>
/// <remarks>
/// Union types aren't ported yet, so <see cref="Instance"/> stands in for the Java's
/// <c>NumericType</c> singleton with a <see cref="ChoiceItemType"/> of the three types, in the
/// Java's member order. A choice coerces as the union does in the cases core XPath meets: an
/// untyped value converts to the first member, <c>xs:double</c>. The full type comes with types
/// and static checking.
/// </remarks>
public static class NumericType
{
    /// <summary>The stand-in for <c>xs:numeric</c>.</summary>
    public static ChoiceItemType Instance { get; } = new NumericChoice();

    // Shows itself as the Java's xs:numeric does in messages.
    private sealed class NumericChoice : ChoiceItemType
    {
        public NumericChoice()
            : base([BuiltInAtomicType.Double, BuiltInAtomicType.Float, BuiltInAtomicType.Decimal])
        {
        }

        public override string ToString() => "xs:numeric";

        // As the Java's NumericType, a LocalUnionType.
        public override Coercion.CoercionPlan? GetCoercionPlan(int version) => Coercion.UnionCoercionPlan.GetInstance(version);
    }

    /// <summary>
    /// Whether a type is numeric: a built-in numeric type, or the union of them (Java
    /// <c>NumericType.isNumericType</c>).
    /// </summary>
    /// <param name="type">The type.</param>
    public static bool IsNumericType(IItemType type) =>
        type is null ? throw new ArgumentNullException(nameof(type)) :
        type.IsPlainType && UType.Numeric.Subsumes(type.UType) ||
        type is ChoiceItemType && type.UType.Equals(UType.Numeric);
}
