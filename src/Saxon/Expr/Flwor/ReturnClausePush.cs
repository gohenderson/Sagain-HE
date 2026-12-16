// Ported from net/sf/saxon/expr/flwor/ReturnClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;

namespace Sagain.Expr.Flwor;

/// <summary>The end of a push-mode tuple stream: evaluates the <c>return</c> expression for each tuple, writing to the outputter.</summary>
/// <remarks>Not ported: <c>close</c>, which does nothing, as <see cref="TuplePush.Close"/> does.</remarks>
/// <param name="outputter">The outputter.</param>
/// <param name="returnExpr">The <c>return</c> expression, elaborated for push mode.</param>
internal sealed class ReturnClausePush(IOutputter outputter, PushEvaluator returnExpr) : TuplePush(outputter)
{
    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context) => Expression.DispatchTailCall(returnExpr(Outputter, context));
}
