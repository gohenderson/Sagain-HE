// Ported from net/sf/saxon/pattern/nodetest/NodeTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.QName;
using Saxon.Type;

namespace Saxon.Pattern.NodeTest;

/// <summary>
/// A node test, as XPath writes after an axis: <c>node()</c>, <c>element(a)</c>,
/// <c>text()</c> and so on. A node test is also an item type, and a predicate the axis
/// methods can filter with. (Java <c>NodeTest</c>.)
/// </summary>
/// <remarks>
/// Not ported yet: <c>explainMismatch</c> takes no <c>TypeHierarchy</c> (it isn't ported, and
/// none of the node tests here use it) and returns null where the Java returns an empty
/// <c>Optional</c>; <c>export()</c> comes with <c>AlphaCode</c>.
/// </remarks>
public interface INodeTest : INodePredicate
{
    /// <summary>The default priority of a template rule whose pattern is this test alone.</summary>
    double DefaultPriority { get; }

    /// <summary>The test that a matching node's name must pass.</summary>
    IQNameTest QNameTest { get; }

    /// <summary>This test as an item type.</summary>
    IItemType ItemType { get; }

    /// <summary>
    /// This test, or the nearest test that matches XML nodes only (for a test that would also
    /// match JNodes).
    /// </summary>
    /// <param name="config">The configuration.</param>
    INodeTest AsXNodeTest(Configuration config);

    /// <summary>The kinds of node this test can match.</summary>
    UType UType { get; }

    /// <summary>Whether a node with xsi:nil="true" can match.</summary>
    bool IsNillable { get; }

    /// <summary>
    /// Why an item doesn't match, if a reason can be given; otherwise null. (The Java's
    /// <c>explainMismatch</c>, without its unused <c>TypeHierarchy</c>.)
    /// </summary>
    /// <param name="item">An item that doesn't match.</param>
    string? ExplainMismatch(IItem item);

    /// <summary>A short description for messages.</summary>
    string ToShortString();

    /// <summary>
    /// The test as written in exported expression trees: for most tests, the alphacode of
    /// <see cref="ItemType"/>. (The Java's default method, <c>export()</c>.)
    /// </summary>
    string Export();
}
