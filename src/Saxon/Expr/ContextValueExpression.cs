// Ported from net/sf/saxon/expr/ContextValueExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Tree.Iter;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>
/// The context value expression, <c>.</c>, where the context isn't known to be a single item.
/// </summary>
/// <remarks>
/// XPath 4.0's <c>Parcel</c> (a context value holding a sequence) isn't ported, so the context
/// value is always a single item or absent. Not ported: streaming.
/// </remarks>
internal class ContextValueExpression : Expression
{
    /// <inheritdoc/>
    public override string ExpressionName => "dott";

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath) =>
        Pattern.AnchorPattern.Instance;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new ContextValueExpression();

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override IItemType ItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => contextItemType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated | StaticProperty.ContextDocumentNodeset;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is ContextValueExpression;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => -1449795238; // Java "ContextValueExpression".hashCode()

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnContextItem;

    /// <inheritdoc/>
    public override bool IsSubtreeExpression => true;

    /// <inheritdoc/>
    public override int NetCost => 0;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        var item = (context ?? throw new ArgumentNullException(nameof(context))).ContextItem;
        if (item is null)
        {
            ReportAbsentContext(context);
        }
        return SingletonIterator.MakeIterator(item);
    }

    /// <summary>Raises the error for an absent context value.</summary>
    /// <param name="context">The dynamic context.</param>
    public void ReportAbsentContext(IXPathContext context) =>
        TypeError("The context value is absent", "XPDY0002", context);

    /// <inheritdoc/>
    public override string ToString() => ".";

    /// <inheritdoc/>
    public override string ToShortString() => ".";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ContextValueElaborator();

    /// <summary>Evaluates the context value.</summary>
    public class ContextValueElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var cie = (ContextValueExpression)Expression;
            return context =>
            {
                var current = context.ContextItem;
                if (current is null)
                {
                    cie.ReportAbsentContext(context);
                }
                return SingletonIterator.MakeIterator(current);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("dott", this);
        output.EndElement();
    }
}
