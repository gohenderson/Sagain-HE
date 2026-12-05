// Ported from net/sf/saxon/type/Derivation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>Ways a schema type can be derived from another, as bit flags (the values of DOM's <c>TypeInfo</c>).</summary>
public static class Derivation
{
    /// <summary>Derivation by restriction.</summary>
    public const int DerivationRestriction = 1;

    /// <summary>Derivation by extension.</summary>
    public const int DerivationExtension = 2;

    /// <summary>Derivation by union.</summary>
    public const int DerivationUnion = 4;

    /// <summary>Derivation by list.</summary>
    public const int DerivationList = 8;

    /// <summary>Derivation by substitution.</summary>
    public const int DeriveBySubstitution = 16;
}
