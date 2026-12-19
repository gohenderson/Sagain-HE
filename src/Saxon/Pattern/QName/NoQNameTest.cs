// Ported from net/sf/saxon/pattern/qname/NoQNameTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;

namespace Sagain.Pattern.QName;

/// <summary>
/// The name test no name passes, as for nodes that have no name. (Java <c>NoQNameTest</c>.)
/// </summary>
internal sealed class NoQNameTest : IQNameTest
{
    private NoQNameTest()
    {
    }

    /// <summary>The only instance. (Java <c>getInstance()</c>.)</summary>
    public static NoQNameTest Instance { get; } = new();

    /// <inheritdoc/>
    public bool Matches(StructuredQName qname) => false;

    /// <inheritdoc/>
    public Affinity Relationship(IQNameTest other) =>
        other is NoQNameTest ? Affinity.SameType : Affinity.SubsumedBy;

    /// <summary>"xs:error", which matches nothing.</summary>
    public string ExportQNameTest() => "xs:error";
}
