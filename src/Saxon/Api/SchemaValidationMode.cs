// New in the port: SaxonCS's Saxon.Api.SchemaValidationMode.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>
/// Whether, and how, to validate a document against a schema. Saxon-HE has no schema
/// processor, so only <see cref="None"/>, <see cref="Preserve"/> and <see cref="Unspecified"/>
/// can be used; the others throw <see cref="NotSupportedException"/> where they are set.
/// </summary>
public enum SchemaValidationMode
{
    /// <summary>No validation: type annotations are removed.</summary>
    None,

    /// <summary>Strict validation (needs a schema processor).</summary>
    Strict,

    /// <summary>Lax validation (needs a schema processor).</summary>
    Lax,

    /// <summary>No validation: existing type annotations are kept.</summary>
    Preserve,

    /// <summary>Not given: the default applies.</summary>
    Unspecified,
}

/// <summary>Checks <see cref="SchemaValidationMode"/> values against what Saxon-HE can do.</summary>
internal static class SchemaValidationModes
{
    /// <summary>The value, if Saxon-HE can do it.</summary>
    /// <exception cref="NotSupportedException">The mode is strict or lax.</exception>
    internal static SchemaValidationMode Check(SchemaValidationMode mode) =>
        mode is SchemaValidationMode.Strict or SchemaValidationMode.Lax
            ? throw new NotSupportedException("Schema validation is not available in this port")
            : mode;
}
