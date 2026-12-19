// Ported from net/sf/saxon/pattern/qname/LocalQNameTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;

namespace Sagain.Pattern.QName;

/// <summary>
/// The name test <c>*:local</c>: any name with a given local part, in any namespace or none.
/// (Java <c>LocalQNameTest</c>.)
/// </summary>
internal sealed class LocalQNameTest : IQNameTest, IEquatable<LocalQNameTest>
{
    /// <summary>A test for names with the local part <paramref name="local"/>.</summary>
    /// <param name="local">The local part.</param>
    public LocalQNameTest(string local)
    {
        LocalName = local ?? throw new ArgumentNullException(nameof(local));
    }

    /// <summary>The local part a name must have.</summary>
    public string LocalName { get; }

    /// <inheritdoc/>
    public bool Matches(StructuredQName qname) =>
        (qname ?? throw new ArgumentNullException(nameof(qname))).LocalPart == LocalName;

    /// <inheritdoc/>
    public Affinity Relationship(IQNameTest other) => other switch
    {
        AnyQNameTest => Affinity.SubsumedBy,
        SpecificQNameTest s => s.StructuredQName.LocalPart == LocalName ? Affinity.Subsumes : Affinity.Disjoint,
        PortableQNameTest p => p.StructuredQName.LocalPart == LocalName ? Affinity.Subsumes : Affinity.Disjoint,
        NamespaceQNameTest => Affinity.Overlaps,
        LocalQNameTest l => l.LocalName == LocalName ? Affinity.SameType : Affinity.Disjoint,
        NoQNameTest => Affinity.Subsumes,
        UnionQNameTest => new UnionQNameTest(this).Relationship(other),
        _ => throw new ArgumentException("Unknown kind of QName test", nameof(other)),
    };

    /// <inheritdoc/>
    public string ExportQNameTest() => ToString();

    /// <summary>The test as XPath writes it: <c>*:local</c>.</summary>
    public override string ToString() => "*:" + LocalName;

    /// <summary>Java's hash code of the local part.</summary>
    public override int GetHashCode() => Str.StringTool.JavaHashCode(LocalName);

    /// <summary>Whether <paramref name="obj"/> is a test for the same local part.</summary>
    public override bool Equals(object? obj) => Equals(obj as LocalQNameTest);

    /// <summary>Whether <paramref name="other"/> is a test for the same local part.</summary>
    public bool Equals(LocalQNameTest? other) => other is not null && other.LocalName == LocalName;
}
