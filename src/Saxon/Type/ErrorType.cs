// Ported from net/sf/saxon/type/ErrorType.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Type.GNode;

namespace Saxon.Type;

/// <summary>
/// The type <c>xs:error</c>, which matches nothing: the item type of an empty sequence, and the
/// type of expressions such as <c>error()</c> that never return. (Java <c>ErrorType</c>.)
/// </summary>
/// <remarks>
/// In the Java it is also an atomic, union and plain type (a schema type with no members);
/// those parts come with casting to union types. Here it is only the item type.
/// </remarks>
public sealed class ErrorType : GNodeType
{
    private ErrorType()
    {
    }

    /// <summary>The only instance.</summary>
    public static ErrorType Instance { get; } = new();

    /// <inheritdoc/>
    public override Genre Genre => Genre.Any;

    /// <summary>A node test that matches no node.</summary>
    /// <param name="config">The configuration (unused).</param>
    public override INodeTest AsXNodeTest(Configuration config) => this;

    /// <inheritdoc/>
    public override UType UType => UType.Void;

    /// <summary>Always false.</summary>
    public override bool Matches(IItem item) => false;

    /// <inheritdoc/>
    public override string BasicAlphaCode => "";

    /// <inheritdoc/>
    public override int PrimitiveType => SaxonType.Item;

    /// <inheritdoc/>
    public override double DefaultPriority => -1000;

    /// <summary><c>xs:untypedAtomic</c>, as in the Java.</summary>
    public override IPlainType AtomizedItemType => BuiltInAtomicType.UntypedAtomic;

    /// <summary>False.</summary>
    public override bool IsAtomizable => false;

    /// <summary>False.</summary>
    public override bool IsNillable => false;

    /// <summary><c>xs:error</c>.</summary>
    public override string ToString() => "xs:error";
}
