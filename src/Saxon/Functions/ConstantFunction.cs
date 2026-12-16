// Ported from net/sf/saxon/functions/ConstantFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>A function of no arguments that always returns the same value (a context function bound to its context).</summary>
internal class ConstantFunction : AbstractFunction
{
    private readonly StructuredQName? _name;
    private readonly SequenceType _resultType;

    /// <summary>Creates the function.</summary>
    /// <param name="name">Its name, or null.</param>
    /// <param name="value">The value it returns.</param>
    /// <param name="resultType">Its result type.</param>
    public ConstantFunction(StructuredQName? name, IGroundedValue value, SequenceType resultType)
    {
        _name = name;
        ConstantValue = value ?? throw new ArgumentNullException(nameof(value));
        _resultType = resultType ?? throw new ArgumentNullException(nameof(resultType));
    }

    /// <summary>Creates an anonymous function.</summary>
    /// <param name="value">The value it returns.</param>
    /// <param name="resultType">Its result type.</param>
    public ConstantFunction(IGroundedValue value, SequenceType resultType)
        : this(null, value, resultType)
    {
    }

    /// <summary>The value the function returns.</summary>
    public IGroundedValue ConstantValue { get; }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => new SpecificFunctionType(_resultType);

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => _name;

    /// <inheritdoc/>
    public override int Arity => 0;

    /// <inheritdoc/>
    public override string Description => "fn(){" + ConstantValue.ToShortString() + "}";

    /// <inheritdoc/>
    public override string ToShortString() => Description;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) => ConstantValue;
}
