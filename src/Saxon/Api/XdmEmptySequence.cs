// Ported from net/sf/saxon/s9api/XdmEmptySequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>The empty sequence.</summary>
public sealed class XdmEmptySequence : XdmValue
{
    private XdmEmptySequence()
        : base(Sagain.Value.EmptySequence.Instance)
    {
    }

    /// <summary>The empty sequence.</summary>
    public static XdmEmptySequence Instance { get; } = new();

    /// <summary>0.</summary>
    public override int Count => 0;
}
