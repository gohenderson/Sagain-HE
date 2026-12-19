// Ported from net/sf/saxon/type/SimpleType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;

namespace Sagain.Type;

/// <summary>A simple type: atomic, list or union.</summary>
internal interface ISimpleType : ISchemaType, IHyperType
{
    /// <summary>Whether this is a list type.</summary>
    bool IsListType { get; }

    /// <summary>Whether this is a union type.</summary>
    bool IsUnionType { get; }

    /// <summary>Whether this is a built-in type.</summary>
    bool IsBuiltInType { get; }

    /// <summary>The built-in type this type is derived from (itself if it's built in).</summary>
    ISchemaType? BuiltInBaseType { get; }

    /// <summary>The typed value of a string, as a value of this type.</summary>
    /// <exception cref="ValidationException">The string isn't valid for the type.</exception>
    IAtomicSequence GetTypedValue(UnicodeString value, INamespaceResolver? resolver, ConversionRules rules);

    /// <summary>Checks a string is valid for the type: null if it is, the failure if not.</summary>
    ValidationFailure? ValidateContent(UnicodeString value, INamespaceResolver? nsResolver, ConversionRules rules);

    /// <summary>The type's whitespace facet: <see cref="Value.Whitespace.Preserve"/>, Replace or Collapse.</summary>
    int WhitespaceAction { get; }

    /// <summary>Applies the type's preprocessing (Saxon's <c>saxon:preprocess</c> facet) to a string.</summary>
    /// <exception cref="ValidationException">The preprocessing failed.</exception>
    UnicodeString Preprocess(UnicodeString input);

    /// <summary>Reverses <see cref="Preprocess"/>, for a value's string value.</summary>
    /// <exception cref="ValidationException">The postprocessing failed.</exception>
    UnicodeString Postprocess(UnicodeString input);

    /// <summary>Whether the type only allows the zero-length string.</summary>
    bool IsZeroLength { get; }
}
