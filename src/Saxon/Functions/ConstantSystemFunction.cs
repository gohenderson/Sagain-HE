// Ported from net/sf/saxon/functions/ConstantSystemFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>A built-in function with no arguments whose result is a constant, such as <c>true()</c>.</summary>
public abstract class ConstantSystemFunction : SystemFunction
{
    private readonly IGroundedValue _value;

    /// <summary>Creates the function.</summary>
    /// <param name="value">Its result.</param>
    protected ConstantSystemFunction(IGroundedValue value)
    {
        _value = value;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) => _value;

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => Literal.MakeLiteral(_value);

    /// <summary>The function <c>true()</c>.</summary>
    public sealed class True : ConstantSystemFunction
    {
        /// <summary>Creates the function.</summary>
        public True()
            : base(BooleanValue.True)
        {
        }
    }

    /// <summary>The function <c>false()</c>.</summary>
    public sealed class False : ConstantSystemFunction
    {
        /// <summary>Creates the function.</summary>
        public False()
            : base(BooleanValue.False)
        {
        }
    }
}
