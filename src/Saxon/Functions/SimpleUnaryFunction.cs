// Ported from net/sf/saxon/functions/SimpleUnaryFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// An anonymous function of one argument made from a delegate, such as the <c>permute</c>
/// function of <c>fn:random-number-generator</c>.
/// </summary>
/// <param name="lambda">What the function does with its argument.</param>
/// <param name="argumentType">Its argument's type.</param>
/// <param name="resultType">Its result type.</param>
internal class SimpleUnaryFunction(Func<ISequence, ISequence> lambda, SequenceType argumentType, SequenceType resultType)
    : AbstractFunction
{
    private readonly Func<ISequence, ISequence> _lambda = lambda ?? throw new ArgumentNullException(nameof(lambda));
    private readonly SequenceType _argumentType = argumentType ?? throw new ArgumentNullException(nameof(argumentType));
    private readonly SequenceType _resultType = resultType ?? throw new ArgumentNullException(nameof(resultType));

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => new SpecificFunctionType(_argumentType, _resultType);

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => null;

    /// <inheritdoc/>
    public override string Description => "simple anonymous " + FunctionItemType;

    /// <inheritdoc/>
    public override int Arity => 1;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        _lambda((arguments ?? throw new ArgumentNullException(nameof(arguments)))[0]);

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) =>
        throw new NotSupportedException("A SimpleUnaryFunction is a transient value that cannot be exported");
}
