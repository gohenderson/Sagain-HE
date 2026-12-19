// Ported from net/sf/saxon/pattern/qname/SpecificQNameTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;

namespace Sagain.Pattern.QName;

/// <summary>
/// The name test for one name, held with its fingerprint in a name pool, so nodes with
/// fingerprints can be tested quickly. (Java <c>SpecificQNameTest</c>.)
/// </summary>
/// <remarks>
/// As in the Java, it equals a <see cref="PortableQNameTest"/> for the same name, but the two
/// have different hash codes.
/// </remarks>
internal sealed class SpecificQNameTest : IQNameTest
{
    /// <summary>A test for <paramref name="qName"/>, allocating its fingerprint in <paramref name="pool"/>.</summary>
    /// <param name="qName">The name.</param>
    /// <param name="pool">The name pool.</param>
    public SpecificQNameTest(StructuredQName qName, NamePool pool)
    {
        NamePool = pool ?? throw new ArgumentNullException(nameof(pool));
        StructuredQName = qName ?? throw new ArgumentNullException(nameof(qName));
        Fingerprint = pool.AllocateFingerprint(qName.NamespaceUri, qName.LocalPart);
    }

    /// <summary>A test for the name with fingerprint <paramref name="fingerprint"/> in <paramref name="pool"/>.</summary>
    /// <param name="pool">The name pool.</param>
    /// <param name="fingerprint">The fingerprint.</param>
    /// <exception cref="ArgumentException">The pool has no name with that fingerprint.</exception>
    public SpecificQNameTest(NamePool pool, int fingerprint)
    {
        NamePool = pool ?? throw new ArgumentNullException(nameof(pool));
        Fingerprint = fingerprint;
        StructuredQName = pool.GetStructuredQName(fingerprint)
            ?? throw new ArgumentException("Unknown fingerprint " + fingerprint, nameof(fingerprint));
    }

    /// <summary>A test for <paramref name="qName"/>, whose fingerprint in <paramref name="pool"/> is already known.</summary>
    /// <param name="qName">The name.</param>
    /// <param name="pool">The name pool.</param>
    /// <param name="fingerprint">The name's fingerprint in the pool.</param>
    public SpecificQNameTest(StructuredQName qName, NamePool pool, int fingerprint)
    {
        NamePool = pool ?? throw new ArgumentNullException(nameof(pool));
        Fingerprint = fingerprint;
        StructuredQName = qName ?? throw new ArgumentNullException(nameof(qName));
    }

    /// <summary>The name a name must equal.</summary>
    public StructuredQName StructuredQName { get; }

    /// <summary>The name's fingerprint.</summary>
    public int Fingerprint { get; }

    /// <summary>The name pool the fingerprint belongs to.</summary>
    public NamePool NamePool { get; }

    /// <inheritdoc/>
    public bool Matches(StructuredQName qname) =>
        (qname ?? throw new ArgumentNullException(nameof(qname))).Equals(StructuredQName);

    /// <inheritdoc/>
    public string ExportQNameTest() => StructuredQName.EQName;

    /// <inheritdoc/>
    public Affinity Relationship(IQNameTest other) => other switch
    {
        AnyQNameTest => Affinity.SubsumedBy,
        SpecificQNameTest s => Fingerprint == s.Fingerprint ? Affinity.SameType : Affinity.Disjoint,
        PortableQNameTest p => StructuredQName.Equals(p.StructuredQName) ? Affinity.SameType : Affinity.Disjoint,
        NamespaceQNameTest n => StructuredQName.HasUri(n.Namespace) ? Affinity.SubsumedBy : Affinity.Disjoint,
        LocalQNameTest l => StructuredQName.LocalPart == l.LocalName ? Affinity.SubsumedBy : Affinity.Disjoint,
        NoQNameTest => Affinity.Subsumes,
        UnionQNameTest => new UnionQNameTest(this).Relationship(other),
        _ => throw new ArgumentException("Unknown kind of QName test", nameof(other)),
    };

    /// <summary>The name as an EQName: <c>Q{uri}local</c>.</summary>
    public override string ToString() => StructuredQName.EQName;

    /// <summary>The fingerprint.</summary>
    public override int GetHashCode() => Fingerprint;

    /// <summary>
    /// Whether <paramref name="obj"/> is a <see cref="SpecificQNameTest"/> with the same
    /// fingerprint, or a <see cref="PortableQNameTest"/> for the same name.
    /// </summary>
    public override bool Equals(object? obj) => obj switch
    {
        SpecificQNameTest s => s.Fingerprint == Fingerprint,
        PortableQNameTest p => StructuredQName.Equals(p.StructuredQName),
        _ => false,
    };
}
