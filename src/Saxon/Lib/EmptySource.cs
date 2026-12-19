// Ported from net/sf/saxon/lib/EmptySource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Lib;

/// <summary>
/// A dummy source that stands for an empty sequence. A resource resolver (called for
/// <c>doc()</c> or <c>document()</c>, say) can return it, for example when a URI isn't
/// accessible: <c>doc()</c> or <c>document()</c> then returns an empty sequence, and an
/// <c>xsl:include</c> or <c>xsl:import</c> includes an empty stylesheet module.
/// </summary>
internal sealed class EmptySource : Source
{
    private EmptySource()
    {
    }

    /// <summary>The one instance (Java <c>getInstance</c>).</summary>
    public static EmptySource Instance { get; } = new();

    /// <summary>Always null: setting it does nothing, since the source holds no state.</summary>
    public override string? SystemId
    {
        get => null;
        set { }
    }
}
