// Ported from net/sf/saxon/lib/Validation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>The codes for validation modes, such as XQuery's construction mode.</summary>
/// <remarks>Not ported: <c>fromValidationMode</c>, for the s9api's <c>ValidationMode</c>.</remarks>
public static class Validation
{
    /// <summary>An invalid request.</summary>
    public const int Invalid = -1;

    /// <summary>Strict validation.</summary>
    public const int Strict = 1;

    /// <summary>Lax validation.</summary>
    public const int Lax = 2;

    /// <summary>Keep existing type annotations, without validating.</summary>
    public const int Preserve = 3;

    /// <summary>Remove existing type annotations, without validating.</summary>
    public const int Strip = 4;

    /// <summary>A synonym for <see cref="Strip"/>, as XQuery calls it.</summary>
    public const int Skip = 4;

    /// <summary>No validation requested.</summary>
    public const int Default = 0;

    /// <summary>Validation against a named type.</summary>
    public const int ByType = 8;

    /// <summary>The code for a mode's name, or <see cref="Invalid"/>.</summary>
    /// <param name="value">"strict", "lax", "preserve" or "strip".</param>
    public static int GetCode(string value) => value switch
    {
        "strict" => Strict,
        "lax" => Lax,
        "preserve" => Preserve,
        "strip" => Strip,
        _ => Invalid,
    };

    /// <summary>The name of a mode, for messages (XQuery's "skip" for strip).</summary>
    /// <param name="value">The code.</param>
    public static string Describe(int value) => value switch
    {
        Strict => "strict",
        Lax => "lax",
        Preserve => "preserve",
        Strip => "skip",
        ByType => "by type",
        _ => "invalid",
    };
}
