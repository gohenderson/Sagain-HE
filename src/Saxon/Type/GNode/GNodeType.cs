// Ported from net/sf/saxon/type/gnode/GNodeType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Pattern.QName;

namespace Saxon.Type.GNode;

/// <summary>
/// The base of the node types: item types that match nodes, which are also node tests.
/// (Java <c>GNodeType</c>.)
/// </summary>
/// <remarks>
/// Not ported yet:
/// <c>getCoercionPlan</c> (<c>type.coercion</c>) and <c>asChoiceItemType</c>.
/// <c>isAtomizable(TypeHierarchy)</c> is the property <see cref="IsAtomizable"/>, and
/// <see cref="ExplainMismatch"/> takes no <c>TypeHierarchy</c> (see <see cref="INodeTest"/>).
/// </remarks>
internal abstract class GNodeType : IItemTypeWithSequenceTypeCache, INodeTest
{
    private SequenceTypeCache? _sequenceTypes;

    /// <inheritdoc/>
    public Value.SequenceType One() => (_sequenceTypes ??= new SequenceTypeCache(this)).One;

    /// <inheritdoc/>
    public Value.SequenceType ZeroOrOne() => (_sequenceTypes ??= new SequenceTypeCache(this)).ZeroOrOne;

    /// <inheritdoc/>
    public Value.SequenceType OneOrMore() => (_sequenceTypes ??= new SequenceTypeCache(this)).OneOrMore;

    /// <inheritdoc/>
    public Value.SequenceType ZeroOrMore() => (_sequenceTypes ??= new SequenceTypeCache(this)).ZeroOrMore;

    /// <summary><see cref="Om.Genre.Any"/> (the node types for XML nodes say <see cref="Om.Genre.XNode"/>).</summary>
    public virtual Genre Genre => Genre.Any;

    /// <summary>False.</summary>
    public bool IsAtomicType => false;

    /// <summary>False.</summary>
    public bool IsPlainType => false;

    /// <summary>The type a matching node's content must have: xs:anyType unless the test says otherwise.</summary>
    public virtual ISchemaType ContentType => AnyType.Instance;

    /// <summary>This type.</summary>
    public virtual IItemType PrimitiveItemType => this;

    /// <summary><see cref="SaxonType.GNode"/>.</summary>
    public virtual int PrimitiveType => SaxonType.GNode;

    /// <summary>Whether an item is a node this type matches.</summary>
    /// <param name="item">The item.</param>
    public abstract bool Matches(IItem item);

    /// <summary>Whether a node matches (<see cref="Matches"/>).</summary>
    /// <param name="node">The node.</param>
    public bool Test(IGNode node) => Matches(node);

    /// <summary><see cref="Type.UType.GNode"/>.</summary>
    public virtual UType UType => UType.GNode;

    /// <summary>xs:anyAtomicType.</summary>
    public virtual IPlainType AtomizedItemType => BuiltInAtomicType.AnyAtomic;

    /// <summary>Whether matching nodes can be atomized: true.</summary>
    public virtual bool IsAtomizable => true;

    /// <summary>Null: no reason given.</summary>
    /// <param name="item">The item.</param>
    public virtual string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    public virtual Coercion.CoercionPlan? GetCoercionPlan(int version) => null;

    /// <summary>The test on names: <see cref="AnyQNameTest"/> unless the test says otherwise.</summary>
    public virtual IQNameTest QNameTest => AnyQNameTest.Instance;

    /// <summary>This type.</summary>
    public IItemType ItemType => this;

    /// <summary>The same as <see cref="object.ToString"/>.</summary>
    public virtual string ToShortString() => ToString()!;

    /// <inheritdoc/>
    public abstract double DefaultPriority { get; }

    /// <summary>The default priority mapped to the range 0 to 1: (priority + 1) / 2.</summary>
    public double NormalizedDefaultPriority => (DefaultPriority + 1) / 2;

    /// <inheritdoc/>
    public abstract string BasicAlphaCode { get; }

    /// <summary>The same as <see cref="object.ToString"/>.</summary>
    public virtual string ToExportString() => ToString()!;

    /// <summary>This type.</summary>
    public virtual IItemType NormalizeItemType() => this;

    /// <inheritdoc/>
    public abstract INodeTest AsXNodeTest(Configuration config);

    /// <inheritdoc/>
    public abstract bool IsNillable { get; }

    /// <inheritdoc/>
    public virtual string Export() => AlphaCode.FromItemType(ItemType);
}
