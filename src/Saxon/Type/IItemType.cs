// Ported from net/sf/saxon/type/ItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Type;

/// <summary>An item type, as in XPath's SequenceType syntax: <c>xs:integer</c>, <c>node()</c>, <c>map(*)</c> and so on.</summary>
/// <remarks>
/// .NET Framework has no default interface methods, so the Java's defaults
/// (<c>getNormalizedDefaultPriority</c>, <c>toExportString</c>, <c>normalizeItemType</c>) are
/// implemented by each class. Not yet ported: <c>isAtomizable(TypeHierarchy)</c>,
/// <c>getCoercionPlan</c>, <c>asChoiceItemType</c> and <c>explainMismatch</c>, which need
/// <c>TypeHierarchy</c>, <c>type.coercion</c> and <c>ChoiceItemType</c>.
/// </remarks>
public interface IItemType
{
    /// <summary>The genre of the items the type matches.</summary>
    Genre Genre { get; }

    /// <summary>Whether this is an atomic type.</summary>
    bool IsAtomicType { get; }

    /// <summary>Whether this is an atomic type or a union of atomic types (a "plain" type).</summary>
    bool IsPlainType { get; }

    /// <summary>Whether an item matches the type.</summary>
    bool Matches(IItem item);

    /// <summary>The primitive item type this type is derived from.</summary>
    IItemType PrimitiveItemType { get; }

    /// <summary>The fingerprint of the primitive type (a <see cref="StandardNames"/> constant).</summary>
    int PrimitiveType { get; }

    /// <summary>The <see cref="Type.UType"/> of the type: which primitive types it can hold.</summary>
    UType UType { get; }

    /// <summary>The default priority of a pattern that matches this type.</summary>
    double DefaultPriority { get; }

    /// <summary>The default priority normalized to between 0 and 1: <c>(DefaultPriority + 1) / 2</c>.</summary>
    double NormalizedDefaultPriority { get; }

    /// <summary>The type of the atomized values of items of this type.</summary>
    IPlainType AtomizedItemType { get; }

    /// <summary>The type's alphacode (Saxon's compact notation for item types), as far as it is basic.</summary>
    string BasicAlphaCode { get; }

    /// <summary>The type as it is written in an exported stylesheet package.</summary>
    string ToExportString();

    /// <summary>The type in a normal form, where two equivalent types are the same.</summary>
    IItemType NormalizeItemType();

    /// <summary>Whether items of the type can be atomized (Java <c>isAtomizable(TypeHierarchy)</c>).</summary>
    bool IsAtomizable { get; }

    /// <summary>
    /// Why an item doesn't match the type, for an error message, or null if there's nothing
    /// useful to say (Java <c>explainMismatch</c>, which returns an <c>Optional</c>).
    /// </summary>
    /// <param name="item">The item that doesn't match.</param>
    string? ExplainMismatch(IItem item);

    /// <summary>
    /// The plan for coercing values to this type when it's a required type, or null if no
    /// coercion is needed.
    /// </summary>
    /// <param name="version">The XPath version, such as 31 or 40.</param>
    Coercion.CoercionPlan? GetCoercionPlan(int version);
}
