// Ported from net/sf/saxon/functions/CurrentOutputUri.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// XSLT's <c>current-output-uri()</c>: the URI of the result document being written, or the
/// empty sequence in a temporary output state.
/// </summary>
internal class CurrentOutputUri : ContextAccessorFunction
{
    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        base.GetSpecialProperties(arguments) | StaticProperty.HasSideEffects;

    /// <inheritdoc/>
    public override IFunctionItem BindContext(IXPathContext context)
    {
        var uri = (context ?? throw new ArgumentNullException(nameof(context))).CurrentOutputUri;
        return new ConstantFunction(FunctionName,
            uri is null ? EmptySequence.Instance : new AnyUriValue(uri),
            SequenceType.MakeSequenceType(BuiltInAtomicType.AnyUri, StaticProperty.AllowsZeroOrOne));
    }

    /// <summary>The current output URI, or null.</summary>
    /// <param name="context">The dynamic context.</param>
    public static AnyUriValue? EvaluateItem(IXPathContext context)
    {
        var uri = (context ?? throw new ArgumentNullException(nameof(context))).CurrentOutputUri;
        return uri is null ? null : new AnyUriValue(uri);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        SequenceTool.ItemOrEmpty(EvaluateItem(context));
}
