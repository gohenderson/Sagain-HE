// Ported from net/sf/saxon/pattern/qname/NamespaceQNameTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;

namespace Sagain.Pattern.QName;

/// <summary>
/// The name test <c>prefix:*</c> (or <c>Q{uri}*</c>): any name in a given namespace. (Java
/// <c>NamespaceQNameTest</c>.)
/// </summary>
internal sealed class NamespaceQNameTest : IQNameTest, IEquatable<NamespaceQNameTest>
{
    /// <summary>A test for names in <paramref name="namespace"/>.</summary>
    /// <param name="namespace">The namespace (<see cref="NamespaceUri.Null"/> for none).</param>
    public NamespaceQNameTest(NamespaceUri @namespace)
    {
        Namespace = @namespace ?? throw new ArgumentNullException(nameof(@namespace));
    }

    /// <summary>The namespace a name must be in.</summary>
    public NamespaceUri Namespace { get; }

    /// <inheritdoc/>
    public bool Matches(StructuredQName qname) =>
        (qname ?? throw new ArgumentNullException(nameof(qname))).HasUri(Namespace);

    /// <inheritdoc/>
    public string ExportQNameTest() => ToString();

    /// <inheritdoc/>
    public Affinity Relationship(IQNameTest other) => other switch
    {
        AnyQNameTest => Affinity.SubsumedBy,
        SpecificQNameTest s => s.StructuredQName.HasUri(Namespace) ? Affinity.Subsumes : Affinity.Disjoint,
        PortableQNameTest p => p.StructuredQName.HasUri(Namespace) ? Affinity.Subsumes : Affinity.Disjoint,
        NamespaceQNameTest n => ReferenceEquals(n.Namespace, Namespace) ? Affinity.SameType : Affinity.Disjoint,
        LocalQNameTest => Affinity.Overlaps,
        NoQNameTest => Affinity.Subsumes,
        UnionQNameTest => new UnionQNameTest(this).Relationship(other),
        _ => throw new ArgumentException("Unknown kind of QName test", nameof(other)),
    };

    /// <summary>The test as an EQName wildcard: <c>Q{uri}*</c>.</summary>
    public override string ToString() => "Q{" + Namespace + "}*";

    /// <summary>The namespace's hash code.</summary>
    public override int GetHashCode() => Namespace.GetHashCode();

    /// <summary>Whether <paramref name="obj"/> is a test for the same namespace.</summary>
    public override bool Equals(object? obj) => Equals(obj as NamespaceQNameTest);

    /// <summary>Whether <paramref name="other"/> is a test for the same namespace.</summary>
    public bool Equals(NamespaceQNameTest? other) => other is not null && ReferenceEquals(other.Namespace, Namespace);
}
