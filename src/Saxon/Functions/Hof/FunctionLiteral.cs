// Ported from net/sf/saxon/functions/hof/FunctionLiteral.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Functions.Hof;

/// <summary>A literal whose value is a function item, such as a named function reference <c>fn:abs#1</c>.</summary>
internal class FunctionLiteral : Literal
{
    /// <summary>Creates the literal.</summary>
    /// <param name="value">The function.</param>
    public FunctionLiteral(IFunctionItem value)
        : base(value)
    {
    }

    /// <summary>The function.</summary>
    public IFunctionItem FunctionItem => (IFunctionItem)GroundedValue;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        if (FunctionItem is AbstractFunction fn)
        {
            fn.Simplify();
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (FunctionItem is AbstractFunction fn)
        {
            fn.TypeCheck(visitor, contextInfo);
        }
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => FunctionItem.FunctionItemType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => StaticProperty.NoNodesNewlyCreated | StaticProperty.ComputedFunction;

    /// <inheritdoc/>
    public override bool IsVacuousExpression => false;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var fl2 = new FunctionLiteral(FunctionItem);
        ExpressionTool.CopyLocationInfo(this, fl2);
        return fl2;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is FunctionLiteral lit && ReferenceEquals(lit.FunctionItem, FunctionItem);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => FunctionItem.GetHashCode();

    /// <inheritdoc/>
    public override string ExpressionName => "namedFunctionRef";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        var f = (IFunctionItem)GroundedValue;
        if (f is UserFunction uf)
        {
            new UserFunctionReference(uf).Export(output);
        }
        else
        {
            f.Export(output);
        }
    }
}
