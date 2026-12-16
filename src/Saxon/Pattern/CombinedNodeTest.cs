// Ported from net/sf/saxon/pattern/CombinedNodeTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>
/// A node test that combines two others with <c>union</c>, <c>intersect</c> or <c>except</c>:
/// the optimizer makes one when it merges <c>child::a | child::b</c> into one step.
/// </summary>
/// <remarks>
/// <c>addTypeDetails</c> (for schema types) and the streaming hooks aren't ported.
/// </remarks>
internal sealed class CombinedNodeTest : INodeTest, IEquatable<CombinedNodeTest>
{
    private readonly INodeTest _nodetest1;
    private readonly INodeTest _nodetest2;

    /// <summary>Creates the test.</summary>
    /// <param name="nt1">The first test.</param>
    /// <param name="op">The operator: union, intersect or except.</param>
    /// <param name="nt2">The second test.</param>
    public CombinedNodeTest(INodeTest nt1, OperatorSymbol op, INodeTest nt2)
    {
        _nodetest1 = nt1 ?? throw new ArgumentNullException(nameof(nt1));
        _nodetest2 = nt2 ?? throw new ArgumentNullException(nameof(nt2));
        Operator = op;
    }

    /// <summary>The operator.</summary>
    public OperatorSymbol Operator { get; }

    /// <inheritdoc/>
    public UType UType
    {
        get
        {
            var u1 = _nodetest1.UType;
            var u2 = _nodetest2.UType;
            return Operator switch
            {
                OperatorSymbol.Union => u1.Union(u2),
                OperatorSymbol.Intersect => u1.Intersection(u2),
                OperatorSymbol.Except => u1,
                _ => throw new InvalidOperationException("Unknown operator in Combined Node Test"),
            };
        }
    }

    /// <inheritdoc/>
    public INodeTest AsXNodeTest(Configuration config) =>
        new CombinedNodeTest(_nodetest1.AsXNodeTest(config), Operator, _nodetest2.AsXNodeTest(config));

    /// <inheritdoc/>
    public bool Test(IGNode node) => Operator switch
    {
        OperatorSymbol.Union => _nodetest1.Test(node) || _nodetest2.Test(node),
        OperatorSymbol.Intersect => _nodetest1.Test(node) && _nodetest2.Test(node),
        OperatorSymbol.Except => _nodetest1.Test(node) && !_nodetest2.Test(node),
        _ => throw new InvalidOperationException("Unknown operator in Combined Node Test"),
    };

    /// <inheritdoc/>
    public override string ToString() => "(" + _nodetest1 + " " + Operator.ToDisplayString() + " " + _nodetest2 + ")";

    /// <inheritdoc/>
    public IQNameTest QNameTest
    {
        get
        {
            var b1 = _nodetest1 is IQNameTest;
            var b2 = _nodetest2 is IQNameTest;
            if (b1 && !b2)
            {
                return (IQNameTest)_nodetest1;
            }
            if (b2 && !b1)
            {
                return (IQNameTest)_nodetest2;
            }
            if (!b1)
            {
                return AnyQNameTest.Instance;
            }
            var test1 = _nodetest1.QNameTest;
            var test2 = _nodetest2.QNameTest;
            if (test1.Equals(test2))
            {
                return test1;
            }
            if (Operator == OperatorSymbol.Union)
            {
                return new UnionQNameTest(test1, test2);
            }
            return AnyQNameTest.Instance;
        }
    }

    /// <inheritdoc/>
    public IItemType ItemType =>
        Operator == OperatorSymbol.Union
            ? ChoiceItemType.Of(_nodetest1.ItemType, _nodetest2.ItemType)
            : _nodetest1.ItemType;

    /// <inheritdoc/>
    public string ToShortString() => ToString();

    /// <inheritdoc/>
    public bool IsNillable =>
        // this should err on the safe side
        _nodetest1.IsNillable && _nodetest2.IsNillable;

    /// <inheritdoc/>
    public override int GetHashCode() => _nodetest1.GetHashCode() ^ _nodetest2.GetHashCode();

    /// <inheritdoc/>
    public bool Equals(CombinedNodeTest? other) =>
        other is not null && other._nodetest1.Equals(_nodetest1) && other._nodetest2.Equals(_nodetest2) &&
        other.Operator == Operator;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CombinedNodeTest);

    /// <inheritdoc/>
    public double DefaultPriority => Operator == OperatorSymbol.Union ? _nodetest1.DefaultPriority : 0.25;

    /// <summary>The two tests combined.</summary>
    public IReadOnlyList<INodeTest> ComponentNodeTests => [_nodetest1, _nodetest2];

    /// <summary>One of the two tests.</summary>
    /// <param name="which">0 for the first, 1 for the second.</param>
    public INodeTest GetOperand(int which) => which == 0 ? _nodetest1 : _nodetest2;

    /// <inheritdoc/>
    public string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    public string Export()
    {
        var s1 = _nodetest1.Export();
        var s2 = _nodetest2.Export();
        return "$NT-" + Operator.ToDisplayString() + '(' + s1.Length + '#' + s1 + ',' + s2.Length + "#" + s2 + ')';
    }
}
