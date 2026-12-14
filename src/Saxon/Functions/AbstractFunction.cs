// Ported from net/sf/saxon/functions/AbstractFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The base class of function items: what every function has, and what it can't do as an item.</summary>
/// <remarks>
/// Not ported: <c>getAnnotations</c> (XPath has no annotations), <c>deepEquals</c> (see
/// <see cref="IFunctionItem"/>). <see cref="ArgumentTypes"/> and
/// <see cref="ResultType"/> are the signature, which <see cref="FunctionItemType"/> describes
/// as a type.
/// </remarks>
public abstract class AbstractFunction : IFunctionItem
{
    private readonly object _lock = new();
    private string? _uuid;

    /// <summary>A unique identifier for this function (for function identity).</summary>
    public virtual string UniqueIdentifier
    {
        get
        {
            lock (_lock)
            {
                return _uuid ??= Guid.NewGuid().ToString();
            }
        }
    }

    /// <inheritdoc/>
    public abstract IFunctionItemType FunctionItemType { get; }

    /// <inheritdoc/>
    public abstract StructuredQName? FunctionName { get; }

    /// <inheritdoc/>
    public abstract int Arity { get; }

    /// <inheritdoc/>
    public virtual bool IsSequenceVariadic => false;

    /// <summary>The required type of each argument.</summary>
    public virtual SequenceType[] ArgumentTypes
    {
        get
        {
            if (FunctionItemType.ArgumentTypes is { } argumentTypes)
            {
                return argumentTypes;
            }
            var argTypes = new SequenceType[Arity];
            for (var i = 0; i < argTypes.Length; i++)
            {
                argTypes[i] = SequenceType.AnySequence;
            }
            return argTypes;
        }
    }

    /// <summary>The declared type of the result.</summary>
    public virtual SequenceType ResultType => FunctionItemType.ResultType;

    /// <inheritdoc/>
    public abstract string Description { get; }

    /// <inheritdoc/>
    public virtual OperandRole[] GetOperandRoles()
    {
        var roles = new OperandRole[Arity];
        for (var i = 0; i < roles.Length; i++)
        {
            roles[i] = new OperandRole(0, OperandUsage.Navigation);
        }
        return roles;
    }

    /// <inheritdoc/>
    public virtual bool IsTrustedResultType => false;

    /// <summary>Before XPath 4.0, throws FOTY0015; in 4.0, whether the two are the same function.</summary>
    /// <param name="other">The other function item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="options">The settings of the comparison.</param>
    /// <exception cref="XPathException">Before XPath 4.0 (FOTY0015).</exception>
    public virtual bool DeepEqual40(IFunctionItem other, IXPathContext context, DeepEqual.DeepEqualOptions options)
    {
        if ((options ?? throw new ArgumentNullException(nameof(options))).Version < 40)
        {
            throw new XPathException("Cannot compare function items using deep-equal()", "FOTY0015");
        }
        return Equals(other);
    }

    /// <inheritdoc/>
    public abstract ISequence Call(IXPathContext context, ISequence[] arguments);

    /// <inheritdoc/>
    public virtual IAtomicSequence Atomize() =>
        throw new XPathException("Function items (other than arrays) cannot be atomized", "FOTY0013");

    /// <inheritdoc/>
    public virtual bool IsArray => false;

    /// <inheritdoc/>
    public virtual bool IsMap => false;

    /// <inheritdoc/>
    public virtual Genre Genre => Genre.Function;

    /// <inheritdoc/>
    public virtual UnicodeString UnicodeStringValue =>
        throw new XPathException("The string value of a function is not defined", "FOTY0014");

    // Explicit, so that subclasses' references to the StringValue class still work.
    string IGroundedValue.StringValue => UnicodeStringValue.ToString();

    /// <inheritdoc/>
    public virtual bool EffectiveBooleanValue() =>
        throw new XPathException("A function has no effective boolean value", "XPTY0004");

    /// <summary>Simplifies the function (for an inline function's body).</summary>
    public virtual void Simplify()
    {
    }

    /// <summary>Type-checks the function (for an inline function's body).</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">The static context item type.</param>
    public virtual void TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
    }

    /// <inheritdoc/>
    public virtual IXPathContext MakeNewContext(IXPathContext callingContext, IContextOriginator? originator) =>
        callingContext;

    /// <inheritdoc/>
    public virtual string ToShortString() => Description;

    /// <inheritdoc/>
    public IItem Head() => this;

    /// <inheritdoc/>
    public ISequenceIterator Iterate() => SingletonIterator.MakeIterator(this);

    /// <inheritdoc/>
    public IItem? ItemAt(int n) => ItemDefaults.ItemAt(this, n);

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
    public virtual void Export(ExpressionPresenter output) =>
        throw new NotSupportedException("export() not implemented for " + GetType());
}
