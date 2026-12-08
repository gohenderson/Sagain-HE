// Ported from net/sf/saxon/trans/VisibilityProvenance.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trans;

/// <summary>Where a component's visibility came from.</summary>
public enum VisibilityProvenance
{
    /// <summary>The default for the kind of component.</summary>
    Defaulted,

    /// <summary>A <c>visibility</c> attribute on the declaration.</summary>
    Explicit,

    /// <summary>An <c>xsl:expose</c> declaration.</summary>
    Exposed,

    /// <summary>An <c>xsl:accept</c> declaration.</summary>
    Accepted,

    /// <summary>Derived from the used package.</summary>
    Derived,
}
