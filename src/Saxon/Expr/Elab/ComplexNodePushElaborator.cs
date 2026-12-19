// Ported from net/sf/saxon/expr/elab/ComplexNodePushElaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Expr.Elab;

/// <summary>
/// The elaborator for instructions that construct elements and documents: they are evaluated
/// in push mode, and pull and item evaluation run the push function into a <see cref="SequenceCollector"/>.
/// </summary>
internal abstract class ComplexNodePushElaborator : FallbackElaborator
{
    /// <inheritdoc/>
    public override PullEvaluator ElaborateForPull()
    {
        var pushEval = ElaborateForPush();
        return context =>
        {
            var controller = context.Controller ?? throw new Trans.NoDynamicContextException("No controller available");
            var seq = controller.AllocateSequenceOutputter(1);
            Expression.DispatchTailCall(pushEval(new ComplexContentOutputter(seq), context));
            seq.Close();
            var result = seq.Iterate();
            seq.Reset();
            return result;
        };
    }

    /// <inheritdoc/>
    public override ItemEvaluator ElaborateForItem()
    {
        var pushEval = ElaborateForPush();
        return context =>
        {
            var controller = context.Controller ?? throw new Trans.NoDynamicContextException("No controller available");
            var seq = controller.AllocateSequenceOutputter(1);
            Expression.DispatchTailCall(pushEval(new ComplexContentOutputter(seq), context));
            seq.Close();
            var result = seq.FirstItem;
            seq.Reset();
            return result;
        };
    }

    /// <inheritdoc/>
    public override PushEvaluator ElaborateForPush() => throw new NotSupportedException();
}
