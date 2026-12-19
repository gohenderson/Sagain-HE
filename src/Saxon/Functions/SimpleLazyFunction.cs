// Ported from net/sf/saxon/functions/SimpleLazyFunction.java (Saxon-HE 13.1).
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
/// An anonymous function of no arguments that works its result out only when it's called, such
/// as the <c>next</c> function of <c>fn:random-number-generator</c>.
/// </summary>
/// <param name="lambda">What the function does.</param>
/// <param name="resultType">Its result type.</param>
internal class SimpleLazyFunction(Func<ISequence> lambda, SequenceType resultType) : AbstractFunction
{
    private readonly Func<ISequence> _lambda = lambda ?? throw new ArgumentNullException(nameof(lambda));
    private readonly SequenceType _resultType = resultType ?? throw new ArgumentNullException(nameof(resultType));
    private string? _description;

    /// <summary>Sets the description used in messages.</summary>
    /// <param name="description">The description.</param>
    /// <returns>This function.</returns>
    public SimpleLazyFunction WithDescription(string description)
    {
        _description = description;
        return this;
    }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => new SpecificFunctionType(_resultType);

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => null;

    /// <inheritdoc/>
    public override string Description => _description ?? "simple anonymous " + FunctionItemType;

    /// <inheritdoc/>
    public override int Arity => 0;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) => _lambda();

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) =>
        throw new NotSupportedException("A SimpleLazyFunction is a transient value that cannot be exported");
}
