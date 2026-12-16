// Ported from net/sf/saxon/type/gnode/DocumentNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Trans;

namespace Sagain.Type.GNode;

/// <summary>
/// The test <c>document-node(element-test)</c>: a document node with exactly one element
/// child, which passes the element test, and no text node children. (Java
/// <c>DocumentNodeType</c>.)
/// </summary>
/// <remarks>
/// <para>
/// <see cref="NormalizeItemType"/> doesn't yet turn a choice of element tests into a choice of
/// document tests (<c>ChoiceItemType</c> isn't ported).
/// </para>
/// <para>
/// <see cref="ExplainMismatch"/> given an item that isn't a node says so; the Java's throws
/// a <c>ClassCastException</c> (SAXON-BUGS.md).
/// </para>
/// </remarks>
internal class DocumentNodeType : XNodeType, IEquatable<DocumentNodeType>
{
    /// <summary>A test for documents whose element passes <paramref name="elementTest"/>.</summary>
    /// <param name="elementTest">The element test.</param>
    public DocumentNodeType(XNodeType elementTest)
    {
        ElementTest = elementTest ?? throw new ArgumentNullException(nameof(elementTest));
    }

    /// <summary>The test the document's element must pass.</summary>
    public XNodeType ElementTest { get; }

    /// <summary><see cref="Type.UType.Document"/>.</summary>
    public override UType UType => UType.Document;

    /// <summary>No name: documents have none.</summary>
    public override IQNameTest AllowedNodeNames => NoQNameTest.Instance;

    /// <summary>"ND".</summary>
    public override string BasicAlphaCode => "ND";

    /// <summary>
    /// Whether the item is a document node with no text node children and exactly one
    /// element child, which passes the element test.
    /// </summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item)
    {
        if (item is not INodeInfo node || node.NodeKind != SaxonType.Document)
        {
            return false;
        }
        using var iter = node.IterateChildAxis(AnyGNode.Instance);
        var found = false;
        INodeInfo? n;
        while ((n = (INodeInfo?)iter.Next()) is not null)
        {
            var kind = n.NodeKind;
            if (kind == SaxonType.Text)
            {
                return false;
            }
            if (kind == SaxonType.Element)
            {
                if (found)
                {
                    return false;
                }
                if (ElementTest.Matches(n))
                {
                    found = true;
                }
                else
                {
                    return false;
                }
            }
        }
        return found;
    }

    /// <summary>The element test's default priority.</summary>
    public override double DefaultPriority => ElementTest.DefaultPriority;

    /// <summary><see cref="SaxonType.Document"/>.</summary>
    public override int PrimitiveType => SaxonType.Document;

    /// <summary>The test as XPath writes it: <c>document-node(element-test)</c>.</summary>
    public override string ToString() => "document-node(" + ElementTest + ')';

    /// <summary>A hash code from the element test's.</summary>
    public override int GetHashCode() => ElementTest.GetHashCode() ^ 12345;

    /// <summary>Whether <paramref name="obj"/> is a document test with an equal element test.</summary>
    public override bool Equals(object? obj) => Equals(obj as DocumentNodeType);

    /// <summary>Whether <paramref name="other"/> is a document test with an equal element test.</summary>
    public bool Equals(DocumentNodeType? other) => other is not null && other.ElementTest.Equals(ElementTest);

    /// <summary>
    /// A document test with the element test normalized: a document test, a choice of document
    /// tests if the element test becomes a choice, otherwise this test.
    /// </summary>
    public override IItemType NormalizeItemType()
    {
        var t2 = ElementTest.NormalizeItemType();
        if (t2 is XNodeType x2)
        {
            return new DocumentNodeType(x2);
        }
        if (t2 is ChoiceItemType c2)
        {
            var members = new List<IItemType>();
            foreach (var it in c2.MemberTypes)
            {
                members.Add(new DocumentNodeType((XNodeType)it));
            }
            return new ChoiceItemType(members);
        }
        return this;
    }

    /// <summary>
    /// Why the item doesn't match: text node children, more than one element, or an element
    /// that fails the test; null if none of those.
    /// </summary>
    /// <param name="item">The item.</param>
    public override string? ExplainMismatch(IItem item)
    {
        var explanation = base.ExplainMismatch(item);
        if (explanation is not null)
        {
            return explanation;
        }
        if (item is not INodeInfo node)
        {
            // The Java casts the item to a node, and throws (SAXON-BUGS.md).
            return "The supplied value is " + Err.DescribeGenre((item ?? throw new ArgumentNullException(nameof(item))).Genre);
        }
        using var iter = node.IterateChildAxis(AnyGNode.Instance);
        var found = false;
        INodeInfo? n;
        while ((n = (INodeInfo?)iter.Next()) is not null)
        {
            var kind = n.NodeKind;
            if (kind == SaxonType.Text)
            {
                return "The supplied document node has text node children";
            }
            if (kind == SaxonType.Element)
            {
                if (found)
                {
                    return "The supplied document node has more than one element child";
                }
                if (ElementTest.Matches(n))
                {
                    found = true;
                }
                else
                {
                    var s = "The supplied document node has an element child (" + Err.Depict(n) +
                            ") that does not satisfy the element test";
                    var more = ElementTest.ExplainMismatch(n);
                    if (more is not null)
                    {
                        s += ". " + more;
                    }
                    return s;
                }
            }
        }
        return null;
    }
}
