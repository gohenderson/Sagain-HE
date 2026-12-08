// Ported from net/sf/saxon/expr/HomogeneityChecker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Expr.Sort;
using Saxon.Om;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Type.GNode;

namespace Saxon.Expr;

/// <summary>
/// Checks at run time that the result of a path expression (<c>A/B</c>) is all nodes or all
/// non-nodes, putting nodes into document order. Static type checking usually replaces it with
/// a <see cref="DocumentSorter"/> or removes it.
/// </summary>
/// <remarks>Patterns and export aren't ported yet.</remarks>
public sealed class HomogeneityChecker : UnaryExpression
{
    /// <summary>Creates the checker.</summary>
    /// <param name="base">The path expression.</param>
    public HomogeneityChecker(Expression @base)
        : base(@base)
    {
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.Inspect;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (BaseExpression is HomogeneityChecker)
        {
            return BaseExpression.TypeCheck(visitor, contextInfo);
        }
        Operand.TypeCheck(visitor, contextInfo);
        var th = visitor.Configuration.TypeHierarchy;
        var type = BaseExpression.ItemType;
        if (type.Equals(ErrorType.Instance))
        {
            return BaseExpression;
        }
        var rel = th.Relationship(type, AnyGNodeType.Instance);
        if (rel == Affinity.Disjoint)
        {
            // The expression can't return nodes, so the check is redundant (see bug 4298).
            return BaseExpression;
        }
        if (rel is Affinity.SameType or Affinity.SubsumedBy)
        {
            // The expression always returns nodes, so a document-order sort does the job.
            var savedBase = BaseExpression;
            var parent = ParentExpression;
            var ds = new DocumentSorter(savedBase);
            ExpressionTool.CopyLocationInfo(this, ds);
            ds.ParentExpression = parent;
            return ds;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (BaseExpression is HomogeneityChecker)
        {
            return BaseExpression.Optimize(visitor, contextInfo);
        }
        return base.Optimize(visitor, contextInfo);
    }

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath) =>
        BaseExpression.ToPattern(config, firstInPath);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var hc = new HomogeneityChecker(BaseExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, hc);
        return hc;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        // Unsorted and with duplicates; a DocumentSorter around the path does any sorting needed.
        new HomogeneityCheckerIterator(BaseExpression.Iterate(context), Location);

    /// <inheritdoc/>
    public override string ExpressionName => "homCheck";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new HomogeneityCheckerElaborator();

    /// <summary>Evaluates the check.</summary>
    public class HomogeneityCheckerElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var exp = (HomogeneityChecker)Expression;
            var location = exp.Location;
            var argEval = exp.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => new HomogeneityCheckerIterator(argEval(context), location);
        }
    }
}
