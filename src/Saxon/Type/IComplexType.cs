// Ported from net/sf/saxon/type/ComplexType.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>A complex type.</summary>
/// <remarks>
/// Only what the port uses so far: its variety and whether it has simple content. The content
/// model, attribute uses and the rest come with schema support.
/// </remarks>
public interface IComplexType : ISchemaType
{
    /// <summary>The variety of the type's content.</summary>
    ComplexVariety Variety { get; }

    /// <summary>Whether the type has simple content (or is a simple type's restriction or extension).</summary>
    bool IsSimpleContent { get; }
}
