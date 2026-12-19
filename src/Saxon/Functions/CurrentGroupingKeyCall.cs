// Ported from net/sf/saxon/functions/CurrentGroupingKeyCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>A call on <c>current-grouping-key()</c>.</summary>
internal class CurrentGroupingKeyCall : Expression, ICallable
{
    /// <inheritdoc/>
    public override Expression? ScopingExpression => CurrentGroupCall.FindControllingInstruction(this);

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.AnyAtomic;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new CurrentGroupingKeyCall();

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnCurrentGroup;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public ISequence Call(IXPathContext context, ISequence[] arguments) => SequenceTool.ToLazySequence(Iterate(context));

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CurrentGroupingKeyCallElaborator();

    private sealed class CurrentGroupingKeyCallElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (CurrentGroupingKeyCall)Expression;
            return context =>
            {
                var result = context.CurrentGroupIterator?.CurrentGroupingKey
                             ?? throw new XPathException("There is no current grouping key", "XTDE1071").WithLocation(expr.Location);
                return result.Iterate();
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("currentGroupingKey");
        output.EndElement();
    }
}
