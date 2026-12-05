// Ported from net/sf/saxon/type/SchemaComponent.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>A component of a schema: a type, element or attribute declaration and so on.</summary>
public interface ISchemaComponent
{
    /// <summary>How far the component has got through validation.</summary>
    SchemaValidationStatus ValidationStatus { get; }

    /// <summary>How many times the component has been redefined (xs:redefine), 0 if never.</summary>
    int RedefinitionLevel { get; }
}
