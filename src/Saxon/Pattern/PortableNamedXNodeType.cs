// Ported from net/sf/saxon/pattern/PortableNamedXNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.QName;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Pattern;

/// <summary>
/// A node test for nodes of one kind whose names pass a test, which needs no configuration
/// or name pool: it compares names, not fingerprints. (Java <c>PortableNamedXNodeType</c>.)
/// </summary>
/// <remarks>
/// <see cref="BasicAlphaCode"/> is "NP" for processing instructions and "NN" for namespaces;
/// the Java's gives "NA" for every kind but elements (SAXON-BUGS.md).
/// </remarks>
internal class PortableNamedXNodeType : XNodeType
{
    private readonly int _nodeKind;
    private readonly UType _uType;
    private readonly IQNameTest _qNameTest;

    /// <summary>A test for nodes of a kind whose names pass a test.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="qNameTest">The test on names.</param>
    public PortableNamedXNodeType(int nodeKind, IQNameTest qNameTest)
    {
        _qNameTest = qNameTest ?? throw new ArgumentNullException(nameof(qNameTest));
        _nodeKind = nodeKind;
        _uType = UType.FromTypeCode(nodeKind);
    }

    /// <summary>A test for nodes of a kind with one name.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="requiredName">The name.</param>
    public PortableNamedXNodeType(int nodeKind, StructuredQName requiredName)
        : this(nodeKind, new PortableQNameTest(requiredName))
    {
    }

    /// <summary>Whether the item is a node of the kind whose name passes the test.</summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item) =>
        item is INodeInfo node && node.NodeKind == _nodeKind && _qNameTest.Matches(node.QName);

    /// <summary>The test on names.</summary>
    public override IQNameTest AllowedNodeNames => _qNameTest;

    /// <summary>The kind of node matched.</summary>
    public int NodeKind => _nodeKind;

    /// <summary>The UType of the node kind.</summary>
    public override UType UType => _uType;

    /// <summary>0.</summary>
    public override double DefaultPriority => 0.0;

    /// <summary>The alphacode of the node kind: "NE", "NA", "NP" or "NN" (see the remarks).</summary>
    public override string BasicAlphaCode => _nodeKind switch
    {
        SaxonType.Element => "NE",
        SaxonType.ProcessingInstruction => "NP",
        SaxonType.Namespace => "NN",
        _ => "NA",
    };

    /// <summary>The node kind.</summary>
    public override int PrimitiveType => _nodeKind;

    /// <summary>The test as XPath writes it, such as <c>element(a)</c>.</summary>
    public override string ToString()
    {
        var n = _qNameTest.ToString();
        return _nodeKind switch
        {
            SaxonType.Element => "element(" + n + ")",
            SaxonType.Attribute => "attribute(" + n + ")",
            SaxonType.ProcessingInstruction => "processing-instruction(" + n + ')',
            SaxonType.Namespace => "namespace-node(" + n + ')',
            _ => "???(" + n + ")",
        };
    }

    /// <summary>A hash code from the kind and the name test.</summary>
    public override int GetHashCode() => (_nodeKind << 20) ^ _qNameTest.GetHashCode();

    /// <summary>
    /// Whether <paramref name="obj"/> is a test of the same kind and name test (a
    /// <see cref="NamedXNodeType"/> decides for itself).
    /// </summary>
    public override bool Equals(object? obj) => obj switch
    {
        NamedXNodeType t2 => t2.Equals(this),
        PortableNamedXNodeType p => p._qNameTest.Equals(_qNameTest) && p._nodeKind == _nodeKind,
        _ => false,
    };

    /// <summary>"The node has the wrong node kind or name".</summary>
    /// <param name="item">The item.</param>
    public override string? ExplainMismatch(IItem item) => "The node has the wrong node kind or name";
}
