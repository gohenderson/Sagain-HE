// Ported from net/sf/saxon/ma/MapOrArray.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma;

/// <summary>A map or an array: a function item that holds values.</summary>
/// <remarks>
/// The Java's root JNode (<c>obtainRootJNode</c>) is for XPath 4.0's JNodes, which aren't
/// ported. The Java class only declares that it implements <c>FunctionItem</c>; here it also
/// holds the item and sequence plumbing that every item has (as <c>AbstractFunction</c> does
/// for other function items), which Java gets from the interfaces' default methods.
/// </remarks>
internal abstract class MapOrArray : IFunctionItem
{
    /// <inheritdoc/>
    public abstract bool IsMap { get; }

    /// <inheritdoc/>
    public abstract bool IsArray { get; }

    /// <inheritdoc/>
    public abstract IFunctionItemType FunctionItemType { get; }

    /// <inheritdoc/>
    public abstract StructuredQName? FunctionName { get; }

    /// <inheritdoc/>
    public abstract int Arity { get; }

    /// <inheritdoc/>
    public virtual bool IsSequenceVariadic => false;

    /// <inheritdoc/>
    public abstract OperandRole[] GetOperandRoles();

    /// <inheritdoc/>
    public abstract IXPathContext MakeNewContext(IXPathContext callingContext, IContextOriginator? originator);

    /// <inheritdoc/>
    public abstract string Description { get; }

    /// <inheritdoc/>
    public abstract bool IsTrustedResultType { get; }

    /// <inheritdoc/>
    public abstract bool DeepEqual40(IFunctionItem other, IXPathContext context, Functions.DeepEqual.DeepEqualOptions options);

    /// <inheritdoc/>
    public abstract ISequence Call(IXPathContext context, ISequence[] arguments);

    /// <inheritdoc/>
    public abstract Genre Genre { get; }

    /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <inheritdoc/>
    public abstract IAtomicSequence Atomize();

    /// <inheritdoc/>
    public abstract UnicodeString UnicodeStringValue { get; }

    // Explicit, so that subclasses' references to the StringValue class still work.
    string IGroundedValue.StringValue => UnicodeStringValue.ToString();

    /// <inheritdoc/>
    public abstract bool EffectiveBooleanValue();

    /// <inheritdoc/>
    public abstract string ToShortString();

    /// <inheritdoc/>
    public IItem Head() => this;

    /// <inheritdoc/>
    public ISequenceIterator Iterate() => SingletonIterator.MakeIterator(this);

    /// <inheritdoc/>
    public virtual IItem? ItemAt(int n) => ItemDefaults.ItemAt(this, n);

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length) => ItemDefaults.Subsequence(this, start, length);

    /// <inheritdoc/>
    public int Length => 1;

    /// <inheritdoc/>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public IGroundedValue Materialize() => this;

    /// <inheritdoc/>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);

    /// <inheritdoc/>
    public abstract void Export(ExpressionPresenter output);
}
