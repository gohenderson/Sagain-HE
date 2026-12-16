// Ported from net/sf/saxon/pattern/qname/QNameTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;

namespace Sagain.Pattern.QName;

/// <summary>
/// A test on names: the name part of a node test such as <c>*</c>, <c>p:*</c>, <c>*:local</c>
/// or <c>p:local</c>. (Java <c>QNameTest</c>.)
/// </summary>
/// <remarks>
/// <see cref="Relationship"/> knows the implementations in this namespace and
/// <see cref="UnionQNameTest"/>; given any other, it throws <see cref="ArgumentException"/>
/// (Java <c>IllegalArgumentException</c>).
/// </remarks>
internal interface IQNameTest
{
    /// <summary>Whether a name passes the test.</summary>
    /// <param name="qname">The name.</param>
    bool Matches(StructuredQName qname);

    /// <summary>The test as Saxon writes it in an exported (SEF) package.</summary>
    string ExportQNameTest();

    /// <summary>How this test relates to another: which names pass both.</summary>
    /// <param name="other">The other test.</param>
    Affinity Relationship(IQNameTest other);
}
