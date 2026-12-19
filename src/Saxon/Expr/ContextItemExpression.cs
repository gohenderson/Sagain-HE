// Ported from net/sf/saxon/expr/ContextItemExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>The context item expression, <c>.</c>, where the context is a single item.</summary>
/// <remarks>Not ported: streaming.</remarks>
internal class ContextItemExpression : Expression
{
    private ContextItemStaticInfo _staticInfo = ContextItemStaticInfo.Default;
    private string _errorCodeForAbsentContext = "XPDY0002";
    private bool _absentContextIsTypeError; // absurdly, but that's what the spec says

    /// <inheritdoc/>
    public override string ExpressionName => "dot";

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath) =>
        throw new XPathException("Cannot convert the expression '.' to a PathExprP");

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var cie2 = new ContextItemExpression { _staticInfo = _staticInfo };
        cie2.SetErrorCodeForUndefinedContext(_errorCodeForAbsentContext, false);
        ExpressionTool.CopyLocationInfo(this, cie2);
        return cie2;
    }

    /// <summary>Sets the error raised if the context item is absent.</summary>
    /// <param name="errorCode">The error code.</param>
    /// <param name="isTypeError">Whether it's a type error.</param>
    public void SetErrorCodeForUndefinedContext(string errorCode, bool isTypeError)
    {
        _errorCodeForAbsentContext = errorCode;
        _absentContextIsTypeError = isTypeError;
    }

    /// <summary>The error code raised if the context item is absent.</summary>
    public string ErrorCodeForUndefinedContext => _errorCodeForAbsentContext;

    /// <summary>What is known statically about the context item.</summary>
    public ContextItemStaticInfo StaticInfo
    {
        get => _staticInfo;
        set => _staticInfo = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (contextInfo is null)
        {
            throw new ArgumentNullException(nameof(contextInfo));
        }
        if (contextInfo.Optionality == Optionality.Prohibited)
        {
            visitor.IssueWarning("Evaluation will always fail: there is no context item", "SXWN9027", Location);
            var ee = new ErrorExpression("There is no context item", ErrorCodeForUndefinedContext, _absentContextIsTypeError);
            ee.SetOriginalExpression(this);
            ExpressionTool.CopyLocationInfo(this, ee);
            return ee;
        }
        if (contextInfo.Cardinality != StaticProperty.ExactlyOne)
        {
            return new ContextValueExpression();
        }
        _staticInfo = contextInfo;
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (contextInfo is null)
        {
            throw new XPathException("The context item is undefined at this point")
                .WithErrorCode(ErrorCodeForUndefinedContext)
                .WithLocation(Location)
                .AsTypeErrorIf(_absentContextIsTypeError);
        }
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => _staticInfo.ItemType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => contextItemType;

    /// <summary>Whether the context item might be absent.</summary>
    public bool IsContextPossiblyUndefined => _staticInfo.Optionality != Optionality.Required;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated | StaticProperty.ContextDocumentNodeset;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is ContextItemExpression;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 1765187962; // Java "ContextItemExpression".hashCode()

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

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        var item = (context ?? throw new ArgumentNullException(nameof(context))).ContextItem;
        if (item is null)
        {
            ReportAbsentContext(context);
        }
        return item;
    }

    /// <summary>Raises the error for an absent context item.</summary>
    /// <param name="context">The dynamic context.</param>
    public void ReportAbsentContext(IXPathContext context)
    {
        if (_absentContextIsTypeError)
        {
            TypeError("The context item is absent", ErrorCodeForUndefinedContext, context);
        }
        else
        {
            DynamicError("The context item is absent", ErrorCodeForUndefinedContext, context);
        }
    }

    /// <inheritdoc/>
    public override string ToString() => ".";

    /// <inheritdoc/>
    public override string ToShortString() => ".";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ContextItemElaborator();

    /// <summary>Evaluates <c>.</c>, checking that the context item exists if it might not.</summary>
    public class ContextItemElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var cie = (ContextItemExpression)Expression;
            if (cie.IsContextPossiblyUndefined)
            {
                return context =>
                {
                    var current = context.ContextItem;
                    if (current is null)
                    {
                        cie.ReportAbsentContext(context);
                    }
                    return current;
                };
            }
            return context => context.ContextItem;
        }

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var cie = (ContextItemExpression)Expression;
            if (cie.IsContextPossiblyUndefined)
            {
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
            return context => SingletonIterator.MakeIterator(context.ContextItem);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("dot", this);
        var type = ItemType;
        if (!ReferenceEquals(type, AnyItemType.Instance))
        {
            output.EmitAttribute("type", SequenceType.MakeSequenceType(type, StaticProperty.ExactlyOne).ToAlphaCode());
        }
        if (_staticInfo.Optionality != Optionality.Required)
        {
            output.EmitAttribute("flags", "a");
        }
        output.EndElement();
    }
}
