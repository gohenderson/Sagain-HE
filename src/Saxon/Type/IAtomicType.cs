// Ported from net/sf/saxon/type/AtomicType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>An atomic type: built in (<see cref="BuiltInAtomicType"/>) or user-defined.</summary>
/// <remarks>
/// .NET Framework has no default interface methods, so the Java's defaults (the genre is
/// atomic, the default priority depends on the depth of derivation) are implemented by each
/// class. Members that two parent interfaces both declare are declared again here, as the
/// Java does, so that they aren't ambiguous.
/// </remarks>
internal interface IAtomicType : ISimpleType, IPlainType, ICastingTarget, IAtomicMetadata
{
    /// <summary>Whether this is an atomic type (it is).</summary>
    new bool IsAtomicType { get; }

    /// <summary>
    /// Checks a value of the primitive type is valid for this type: null if it is, the failure
    /// if not. The lexical form is given when the value was made from a string, for
    /// pattern facets.
    /// </summary>
    ValidationFailure? Validate(AtomicValue primValue, UnicodeString? lexicalValue, ConversionRules rules);

    /// <summary>
    /// Whether values of the type can be ordered with <c>lt</c> and friends. If
    /// <paramref name="optimistic"/>, true for types where some values can be (xs:duration,
    /// xs:anyAtomicType).
    /// </summary>
    bool IsOrdered(bool optimistic);

    /// <summary>Whether the type is abstract: no value has it as its type (xs:NOTATION, xs:anyAtomicType).</summary>
    bool IsAbstract { get; }

    /// <summary>Whether this is a primitive type (with xs:integer, xs:dayTimeDuration and friends counted as primitive).</summary>
    bool IsPrimitiveType { get; }

    /// <summary>The primitive atomic type this type is derived from.</summary>
    BuiltInAtomicType PrimitiveAtomicType { get; }

    /// <summary>Whether this is a built-in type.</summary>
    new bool IsBuiltInType { get; }

    /// <summary>A converter from strings to this type.</summary>
    StringConverter GetStringConverter(ConversionRules rules);
}
