// Ported from net/sf/saxon/functions/TreatFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;

namespace Sagain.Functions;

/// <summary>
/// The functions <c>exactly-one()</c>, <c>one-or-more()</c> and <c>zero-or-one()</c>, which
/// return their argument after checking its cardinality.
/// </summary>
/// <remarks>Streaming (<c>getStreamerName</c>) isn't ported.</remarks>
internal abstract class TreatFn : SystemFunction
{
    /// <summary>The cardinality the argument must have.</summary>
    public abstract int RequiredCardinality { get; }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var iterator = arguments[0].Iterate();
        var card = RequiredCardinality;
        iterator = new CardinalityCheckingIterator(iterator, card, MakeRoleDiagnostic, null);
        return new LazySequence(iterator);
    }

    /// <summary>Describes the argument, for the error message.</summary>
    public RoleDiagnostic MakeRoleDiagnostic() =>
        new(RoleDiagnostic.Function, FunctionName.DisplayName, 0, ErrorCodeForTypeErrors);

    /// <summary>The function <c>exactly-one()</c>.</summary>
    public sealed class ExactlyOne : TreatFn
    {
        /// <inheritdoc/>
        public override int RequiredCardinality => StaticProperty.ExactlyOne;

        /// <inheritdoc/>
        public override string ErrorCodeForTypeErrors => "FORG0005";
    }

    /// <summary>The function <c>one-or-more()</c>.</summary>
    public sealed class OneOrMore : TreatFn
    {
        /// <inheritdoc/>
        public override int RequiredCardinality => StaticProperty.AllowsOneOrMore;

        /// <inheritdoc/>
        public override string ErrorCodeForTypeErrors => "FORG0004";
    }

    /// <summary>The function <c>zero-or-one()</c>.</summary>
    public sealed class ZeroOrOne : TreatFn
    {
        /// <inheritdoc/>
        public override int RequiredCardinality => StaticProperty.AllowsZeroOrOne;

        /// <inheritdoc/>
        public override string ErrorCodeForTypeErrors => "FORG0003";
    }
}
