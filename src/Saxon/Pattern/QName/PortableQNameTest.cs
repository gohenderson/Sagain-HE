// Ported from net/sf/saxon/pattern/qname/PortableQNameTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;

namespace Sagain.Pattern.QName;

/// <summary>
/// The name test for one name, held as a <see cref="Om.StructuredQName"/> rather than a
/// fingerprint, so it works with any name pool. (Java <c>PortableQNameTest</c>.)
/// </summary>
/// <remarks>
/// As in the Java, it equals a <see cref="SpecificQNameTest"/> for the same name, but the two
/// have different hash codes, and its <see cref="ToString"/> gives only the local part.
/// </remarks>
internal sealed class PortableQNameTest : IQNameTest
{
    /// <summary>A test for the name <paramref name="qName"/>.</summary>
    /// <param name="qName">The name.</param>
    public PortableQNameTest(StructuredQName qName)
    {
        StructuredQName = qName ?? throw new ArgumentNullException(nameof(qName));
    }

    /// <summary>The name a name must equal.</summary>
    public StructuredQName StructuredQName { get; }

    /// <inheritdoc/>
    public bool Matches(StructuredQName qname) =>
        (qname ?? throw new ArgumentNullException(nameof(qname))).Equals(StructuredQName);

    /// <inheritdoc/>
    public string ExportQNameTest() => StructuredQName.EQName;

    /// <inheritdoc/>
    public Affinity Relationship(IQNameTest other) => other switch
    {
        AnyQNameTest => Affinity.SubsumedBy,
        SpecificQNameTest s => StructuredQName.Equals(s.StructuredQName) ? Affinity.SameType : Affinity.Disjoint,
        PortableQNameTest p => StructuredQName.Equals(p.StructuredQName) ? Affinity.SameType : Affinity.Disjoint,
        NamespaceQNameTest n => StructuredQName.HasUri(n.Namespace) ? Affinity.SubsumedBy : Affinity.Disjoint,
        LocalQNameTest l => StructuredQName.LocalPart == l.LocalName ? Affinity.SubsumedBy : Affinity.Disjoint,
        NoQNameTest => Affinity.Subsumes,
        UnionQNameTest => new UnionQNameTest(this).Relationship(other),
        _ => throw new ArgumentException("Unknown kind of QName test", nameof(other)),
    };

    /// <summary>The local part of the name (as the Java gives it).</summary>
    public override string ToString() => StructuredQName.LocalPart;

    /// <summary>The name's hash code.</summary>
    public override int GetHashCode() => StructuredQName.GetHashCode();

    /// <summary>
    /// Whether <paramref name="obj"/> is a <see cref="PortableQNameTest"/> or a
    /// <see cref="SpecificQNameTest"/> for the same name.
    /// </summary>
    public override bool Equals(object? obj) => obj switch
    {
        PortableQNameTest p => p.StructuredQName.Equals(StructuredQName),
        SpecificQNameTest s => s.StructuredQName.Equals(StructuredQName),
        _ => false,
    };
}
