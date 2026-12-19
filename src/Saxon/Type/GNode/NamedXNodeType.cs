// Ported from net/sf/saxon/type/gnode/NamedXNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Trans;
using Sagain.Tree.Tiny;

namespace Sagain.Type.GNode;

/// <summary>
/// A node test for nodes of one kind whose names pass a test and, for elements and
/// attributes, whose type annotation matches: <c>element(a)</c>, <c>attribute(*, xs:date)</c>,
/// <c>processing-instruction(p)</c> and so on. (Java <c>NamedXNodeType</c>.)
/// </summary>
/// <remarks>
/// <para>Not ported yet, with what they wait for:</para>
/// <list type="bullet">
/// <item>in <see cref="IsAtomizable"/>, complex types with element-only content (schema
/// support): every complex type ported so far allows mixed content, so it's always
/// true;</item>
/// <item>in <see cref="ToExportString"/>, anonymous types (schema support): the type's own
/// EQName is written.</item>
/// </list>
/// <para>
/// <see cref="ExplainMismatch"/> given an item that isn't a node says so; the Java's throws
/// a <c>ClassCastException</c> (SAXON-BUGS.md).
/// </para>
/// </remarks>
internal class NamedXNodeType : XNodeType, INamedXNodePredicate, INodeVectorMatchMaker
{
    private readonly int _kind;
    private readonly IQNameTest _nameTest;
    private readonly ISchemaType _schemaType;
    private readonly bool _nillable;

    /// <summary>A test with a name test, a type and nillability.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="nameTest">The test on names, or null for any name.</param>
    /// <param name="schemaType">The type the node's annotation must be or derive from.</param>
    /// <param name="nillable">Whether nilled elements match.</param>
    /// <param name="config">The configuration.</param>
    public NamedXNodeType(int nodeKind, IQNameTest? nameTest, ISchemaType schemaType, bool nillable, Configuration config)
    {
        _kind = nodeKind;
        _nameTest = nameTest ?? AnyQNameTest.Instance;
        _schemaType = schemaType ?? throw new ArgumentNullException(nameof(schemaType));
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        _nillable = nillable;
    }

    /// <summary>A test on the name alone (any type, nilled elements allowed).</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="nameTest">The test on names.</param>
    /// <param name="config">The configuration.</param>
    public NamedXNodeType(int nodeKind, IQNameTest nameTest, Configuration config)
    {
        _kind = nodeKind;
        _nameTest = nameTest ?? throw new ArgumentNullException(nameof(nameTest));
        _schemaType = AnyType.Instance;
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        _nillable = true;
        ImplicitSchemaType = true;
    }

    /// <summary>A test for one name (any type, nilled elements allowed).</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="nameTest">The name.</param>
    /// <param name="config">The configuration, whose name pool gives the name's fingerprint.</param>
    public NamedXNodeType(int nodeKind, StructuredQName nameTest, Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        _kind = nodeKind;
        _nameTest = new SpecificQNameTest(nameTest, config.NamePool);
        _schemaType = AnyType.Instance;
        _nillable = true;
        ImplicitSchemaType = true;
    }

    /// <summary>A test for nodes of a kind with a name.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="uri">The name's namespace.</param>
    /// <param name="localName">The name's local part.</param>
    /// <param name="config">The configuration.</param>
    public static INodeTest Make(int nodeKind, NamespaceUri uri, string localName, Configuration config) =>
        new NamedXNodeType(nodeKind, new StructuredQName("", uri, localName), config);

    /// <summary>A test for nodes of a kind with the name that has a fingerprint.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="fingerprint">The name's fingerprint in the configuration's name pool.</param>
    /// <param name="config">The configuration.</param>
    public static INodeTest Make(int nodeKind, int fingerprint, Configuration config) =>
        new NamedXNodeType(nodeKind,
            (config ?? throw new ArgumentNullException(nameof(config))).NamePool.GetStructuredQName(fingerprint)
            ?? throw new ArgumentException("Unknown fingerprint " + fingerprint, nameof(fingerprint)),
            config);

    /// <summary>
    /// Whether the type wasn't written in the test (as in <c>element(a)</c>), which changes
    /// the default priority.
    /// </summary>
    public bool ImplicitSchemaType { get; set; }

    /// <summary>The UType of the node kind (<see cref="Type.UType.Any"/> for other kinds).</summary>
    public override UType UType => _kind switch
    {
        SaxonType.Element => UType.Element,
        SaxonType.Attribute => UType.Attribute,
        SaxonType.ProcessingInstruction => UType.Pi,
        SaxonType.Namespace => UType.Namespace,
        _ => UType.Any,
    };

    /// <summary>The test on names.</summary>
    public override IQNameTest QNameTest => _nameTest;

    /// <summary>The test on names.</summary>
    public override IQNameTest AllowedNodeNames => _nameTest;

    /// <summary>The fingerprint for a test on one name, otherwise -1.</summary>
    public int RequiredFingerprint => _nameTest is SpecificQNameTest q ? q.Fingerprint : -1;

    /// <summary>The test for any node of the kind.</summary>
    public override IItemType PrimitiveItemType => NodeKindType.MakeNodeKindTest(_kind);

    /// <summary>The name for a test on one name, otherwise null.</summary>
    public StructuredQName? MatchingNodeName => (_nameTest as SpecificQNameTest)?.StructuredQName;

    /// <summary>
    /// Whether the right kind and fingerprint are enough: for an element, if any type is
    /// allowed and nilled elements match; for an attribute, if any type is allowed.
    /// </summary>
    public bool IsFingerprintSufficient
    {
        get
        {
            if (_kind == SaxonType.Element)
            {
                return _nillable && _schemaType.Equals(AnyType.Instance);
            }
            if (_kind == SaxonType.Attribute)
            {
                return _schemaType.Equals(BuiltInAtomicType.AnyAtomic) || ReferenceEquals(_schemaType, AnyType.Instance);
            }
            return true;
        }
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>Whether nilled elements match.</summary>
    public override bool IsNillable => _nillable;

    /// <summary>The type a matching node's annotation must be or derive from.</summary>
    public override ISchemaType ContentType => _schemaType;

    /// <summary>The kind of node matched.</summary>
    public int NodeKind => _kind;

    /// <summary>
    /// Whether the item is a node of the right kind whose name passes the test (by
    /// fingerprint, when both have one), whose type annotation matches, and which isn't
    /// nilled unless nilled elements match.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <exception cref="XPathException">
    /// Two different types have the annotation's name (XTSE0220).
    /// </exception>
    public override bool Matches(IItem item)
    {
        if (item is not INodeInfo node)
        {
            return false;
        }
        if (node.NodeKind != _kind)
        {
            return false;
        }
        if (node.HasFingerprint && _nameTest is SpecificQNameTest qTest)
        {
            return qTest.Fingerprint == node.Fingerprint
                   && MatchesAnnotation(node.SchemaType)
                   && (_nillable || !IsNilled(node));
        }
        return _nameTest.Matches(node.QName)
               && MatchesAnnotation(node.SchemaType)
               && (_nillable || !IsNilled(node));
    }

    /// <summary>
    /// Tests a node of a tiny tree by its number. For a test on one name with no condition on
    /// the type, only the node kind and fingerprint are looked at.
    /// </summary>
    /// <param name="tree">The tree.</param>
    public Predicate<int> GetMatcher(INodeVectorTree tree)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }
        if (_nameTest is SpecificQNameTest q && ReferenceEquals(_schemaType, AnyType.Instance) && _nillable)
        {
            var requiredFingerprint = q.Fingerprint;
            return nodeNr => (tree.GetNodeKind(nodeNr) & 0x0f) == _kind
                             && tree.GetFingerprint(nodeNr) == requiredFingerprint;
        }
        return nodeNr => (tree.GetNodeKind(nodeNr) & 0x0f) == _kind && Matches(tree.GetNode(nodeNr));
    }

    // Java Nilled_1.isNilled: only an element can be nilled.
    private static bool IsNilled(INodeInfo node) => node.NodeKind == SaxonType.Element && node.IsNilled;

    private bool MatchesAnnotation(ISchemaType? annotation)
    {
        if (annotation is null)
        {
            return true;
        }
        if (ReferenceEquals(_schemaType, AnyType.Instance))
        {
            return true;
        }
        if (annotation.Fingerprint == _schemaType.Fingerprint)
        {
            if (annotation.Equals(_schemaType))
            {
                return true;
            }
            throw new XPathException("There are two different types with the same name " + annotation.EQName +
                                     "; this probably means the schema has been loaded twice, once to validate a source document, " +
                                     "and once as a static schema import.", "XTSE0220");
        }
        var r = Subsumption.SchemaTypeRelationship(annotation, _schemaType);
        return r is Affinity.SameType or Affinity.SubsumedBy;
    }

    /// <summary>
    /// The default priority, from the name test and whether the type was written: -0.5, -0.25
    /// or 0 without a type, 0, 0.125 or 0.25 with one; for a union of names, the highest of
    /// theirs.
    /// </summary>
    public override double DefaultPriority => GetDefaultPriority(ImplicitSchemaType, _nameTest);

    private static double GetDefaultPriority(bool implicitSchemaType, IQNameTest nameTest)
    {
        if (nameTest is UnionQNameTest union)
        {
            var max = double.NegativeInfinity;
            foreach (var qTest in union.Tests)
            {
                var prio = GetDefaultPriority(implicitSchemaType, qTest);
                if (prio > max)
                {
                    max = prio;
                }
            }
            return max;
        }
        if (implicitSchemaType)
        {
            return nameTest switch
            {
                AnyQNameTest => -0.5,
                SpecificQNameTest => 0,
                LocalQNameTest or NamespaceQNameTest => -0.25,
                _ => 0,
            };
        }
        return nameTest switch
        {
            AnyQNameTest => 0,
            SpecificQNameTest => 0.25,
            LocalQNameTest or NamespaceQNameTest => 0.125,
            _ => 0,
        };
    }

    /// <summary>The node kind.</summary>
    public override int PrimitiveType => _kind;

    /// <summary>
    /// The type of a matching node's typed value: the content type if it's atomic, the item type
    /// of a list type (or of a complex type's simple content) if that's atomic, otherwise
    /// xs:anyAtomicType.
    /// </summary>
    public override IPlainType AtomizedItemType
    {
        get
        {
            try
            {
                if (_schemaType.IsAtomicType)
                {
                    return (IAtomicType)_schemaType;
                }
                if (_schemaType is IListType list)
                {
                    if (list.ItemType.IsAtomicType)
                    {
                        return (IAtomicType)list.ItemType;
                    }
                }
                else if (_schemaType is IComplexType { IsSimpleContent: true } complex)
                {
                    var ctype = complex.SimpleContentType!;
                    if (ctype.IsAtomicType)
                    {
                        return (IAtomicType)ctype;
                    }
                    if (ctype is IListType contentList && contentList.ItemType.IsAtomicType)
                    {
                        return (IAtomicType)contentList.ItemType;
                    }
                }
            }
            catch (MissingComponentException)
            {
                return BuiltInAtomicType.AnyAtomic;
            }
            return BuiltInAtomicType.AnyAtomic;
        }
    }

    /// <summary>Whether matching nodes can be atomized: true (see the remarks).</summary>
    public override bool IsAtomizable => true;

    /// <summary>The test as XPath writes it, such as <c>element(a)</c> or <c>attribute(*, Q{…}date)</c>.</summary>
    public override string ToString()
    {
        var displayedType = "";
        if (!ReferenceEquals(_schemaType, AnyType.Instance) && !ReferenceEquals(_schemaType, Untyped.Instance)
            && !ReferenceEquals(_schemaType, BuiltInAtomicType.UntypedAtomic))
        {
            displayedType = ", " + _schemaType.EQName;
            if (_nillable)
            {
                displayedType += "?";
            }
        }
        return _kind switch
        {
            SaxonType.Element => "element(" + _nameTest + displayedType + ')',
            SaxonType.Attribute => "attribute(" + _nameTest + displayedType + ')',
            SaxonType.ProcessingInstruction => "processing-instruction(" + _nameTest + ")",
            SaxonType.Namespace => "namespace(" + _nameTest + ")",
            _ => "???",
        };
    }

    /// <summary>The test as Saxon exports it: <c>element(name,type)</c> or <c>attribute(name,type)</c>, with "?" if nillable.</summary>
    public override string ToExportString() =>
        (_kind == SaxonType.Element ? "element(" : "attribute(") +
        _nameTest + ',' + _schemaType.EQName + (_nillable ? "?" : "") + ')';

    /// <summary>A hash code from the kind and the type.</summary>
    public override int GetHashCode() => (_kind << 20) ^ _schemaType.GetHashCode();

    /// <summary>
    /// Whether <paramref name="obj"/> is a test of the same kind, name test, type and
    /// nillability, or a <see cref="PortableNamedXNodeType"/> of the same kind and name test.
    /// </summary>
    public override bool Equals(object? obj) => obj switch
    {
        NamedXNodeType t2 => t2._kind == _kind && t2._nameTest.Equals(_nameTest)
                             && ReferenceEquals(t2._schemaType, _schemaType) && t2._nillable == _nillable,
        PortableNamedXNodeType p2 => p2.NodeKind == _kind && p2.AllowedNodeNames.Equals(_nameTest),
        _ => false,
    };

    /// <summary>
    /// The simplest equivalent test: a choice of tests for a union of names, the plain node-kind
    /// test if any name, any type and nilled elements are allowed, otherwise this test.
    /// </summary>
    public override IItemType NormalizeItemType()
    {
        if (_nameTest is UnionQNameTest union)
        {
            // element(a|b, T) is element(a, T) | element(b, T)
            var members = new List<IItemType>();
            foreach (var test in union.Tests)
            {
                members.Add(new NamedXNodeType(_kind, test, _schemaType, _nillable, Configuration));
            }
            return new ChoiceItemType(members);
        }
        if (_nameTest is AnyQNameTest && _nillable && ReferenceEquals(_schemaType, AnyType.Instance))
        {
            return NodeKindType.Of(_kind);
        }
        return this;
    }

    /// <summary>Why the item doesn't match: its name, its type annotation or xsi:nil; null if none of those.</summary>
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
            return "The supplied value is " + Err.DescribeGenre((item ?? throw new ArgumentNullException(nameof(item))).Genre);
        }
        if (!_nameTest.Matches(NameOfNode.MakeName(node).StructuredQName))
        {
            return "The node name does not match";
        }
        if (!MatchesAnnotation(node.SchemaType))
        {
            if (ReferenceEquals(node.SchemaType, Untyped.Instance) || ReferenceEquals(node.SchemaType, BuiltInAtomicType.UntypedAtomic))
            {
                return "The supplied node has not been schema-validated";
            }
            return "The supplied node has the wrong type annotation (" + node.SchemaType!.Description + ")";
        }
        if (IsNilled(node) && !_nillable)
        {
            return "The supplied node has xsi:nil='true', which the required type does not allow";
        }
        return null;
    }

    /// <summary>The alphacode of the node kind, such as "NE".</summary>
    public override string BasicAlphaCode => _kind switch
    {
        SaxonType.Element => "NE",
        SaxonType.Attribute => "NA",
        SaxonType.Text => "NT",
        SaxonType.Comment => "NC",
        SaxonType.ProcessingInstruction => "NP",
        SaxonType.Document => "ND",
        SaxonType.Namespace => "NN",
        _ => "*",
    };
}
