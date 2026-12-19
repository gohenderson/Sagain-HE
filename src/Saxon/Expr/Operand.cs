// Ported from net/sf/saxon/expr/Operand.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Sagain.Expr.Parser;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// An operand of an expression: the link from a parent expression to one of its children,
/// with the role the child plays. An operand is a sequence of one operand, so it can be used
/// wherever <see cref="Expression.Operands"/> is.
/// </summary>
/// <remarks>
/// <c>detachChild()</c>, a debugging aid that does nothing unless a flag is compiled in, isn't
/// ported. The Java's <c>ExpressionOwner</c> interface isn't either (nothing else implements it yet).
/// </remarks>
internal sealed class Operand : IEnumerable<Operand>
{
    private Expression? _childExpression;

    /// <summary>An operand.</summary>
    /// <param name="parentExpression">The parent expression.</param>
    /// <param name="childExpression">
    /// The child expression, or null if the parent sets it later (as the Java does for variable
    /// bindings, before its child exists).
    /// </param>
    /// <param name="role">The child's role.</param>
    public Operand(Expression parentExpression, Expression? childExpression, OperandRole role)
    {
        ParentExpression = parentExpression ?? throw new ArgumentNullException(nameof(parentExpression));
        OperandRole = role ?? throw new ArgumentNullException(nameof(role));
        if (childExpression is not null)
        {
            ChildExpression = childExpression;
        }
    }

    /// <summary>The parent expression.</summary>
    public Expression ParentExpression { get; }

    /// <summary>The child expression, or null while it hasn't been set (the Java's getter gives null).</summary>
    public Expression? ChildExpressionOrNull => _childExpression;

    /// <summary>
    /// The child expression. Setting it makes the parent adopt the new child and forget its
    /// static properties.
    /// </summary>
    public Expression ChildExpression
    {
        get => _childExpression ?? throw new InvalidOperationException("Operand has no child expression yet");
        set
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            if (!ReferenceEquals(value, _childExpression))
            {
                if (OperandRole.IsConstrainedClass)
                {
                    if (OperandRole.Constraint is not null)
                    {
                        if (!OperandRole.Constraint(value))
                        {
                            throw new InvalidOperationException("Operand constraint violated");
                        }
                    }
                    else if (_childExpression is not null && value.GetType() != _childExpression.GetType())
                    {
                        throw new InvalidOperationException("Operand class constraint violated");
                    }
                }
                _childExpression = value;
                ParentExpression.AdoptChildExpression(value);
                ParentExpression.ResetLocalStaticProperties();
            }
        }
    }

    /// <summary>The child's role.</summary>
    public OperandRole OperandRole { get; set; }

    /// <summary>Whether the child sets a new focus for other operands.</summary>
    public bool SetsNewFocus => OperandRole.IsSettingNewFocus;

    /// <summary>Whether the child has special rules for its focus.</summary>
    public bool HasSpecialFocusRules => OperandRole.IsWithSpecialFocusRules;

    /// <summary>Whether the child is evaluated with the parent's focus.</summary>
    public bool HasSameFocus => OperandRole.HasSameFocus;

    /// <summary>Whether the child is evaluated in a higher-order way.</summary>
    public bool IsHigherOrder => OperandRole.IsHigherOrder;

    /// <summary>Whether the child may be evaluated repeatedly.</summary>
    public bool IsEvaluatedRepeatedly => OperandRole.IsEvaluatedRepeatedly;

    /// <summary>How the child's value is used; setting it changes the role.</summary>
    public OperandUsage Usage
    {
        get => OperandRole.Usage;
        set => OperandRole = new OperandRole(OperandRole.Properties, value, OperandRole.RequiredType);
    }

    /// <summary>The type the child must have.</summary>
    public SequenceType RequiredType => OperandRole.RequiredType;

    /// <summary>Whether the child is one of a choice of operands.</summary>
    public bool IsInChoiceGroup => OperandRole.IsInChoiceGroup;

    /// <summary>This operand, as a sequence of one.</summary>
    public IEnumerator<Operand> GetEnumerator()
    {
        yield return this;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    /// Type-checks the child and replaces it with the result. An error that would only happen
    /// if the child were evaluated becomes a warning, and the child an expression that throws it.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public void TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, ChildExpression.Location);
        try
        {
            ChildExpression = ChildExpression.TypeCheck(visitor, contextInfo);
        }
        catch (XPathException e) when (!e.MaybeWithLocation(ChildExpression.Location).IsReportableStatically)
        {
            // An error that is reportable statically passes, with its location added by the
            // filter: catching it and throwing it again here would use stack for every level
            // of a deeply nested expression (StackGuard)
            visitor.StaticContext.IssueWarning(
                "Evaluation will always throw a dynamic error: " + e.Message, "SXWN9027", ChildExpression.Location);
            ChildExpression = new ErrorExpression(e);
        }
    }

    /// <summary>Optimizes the child and replaces it with the result, as <see cref="TypeCheck"/> does.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public void Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, ChildExpression.Location);
        try
        {
            ChildExpression = ChildExpression.Optimize(visitor, contextInfo);
        }
        catch (XPathException e) when (!e.MaybeWithLocation(ChildExpression.Location).IsReportableStatically)
        {
            // An error that is reportable statically passes, with its location added by the
            // filter: catching it and throwing it again here would use stack for every level
            // of a deeply nested expression (StackGuard)
            visitor.StaticContext.IssueWarning(
                "Evaluation will always throw a dynamic error: " + e.Message, "SXWN9027", ChildExpression.Location);
            ChildExpression = new ErrorExpression(e);
        }
    }

    /// <summary>The usage that follows from a type: absorption for plain types, navigation for nodes and items, otherwise inspection.</summary>
    /// <param name="type">The type.</param>
    public static OperandUsage TypeDeterminedUsage(IItemType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        if (type.IsPlainType)
        {
            return OperandUsage.Absorption;
        }
        if (type is INodeTest || ReferenceEquals(type, AnyItemType.Instance))
        {
            return OperandUsage.Navigation;
        }
        return OperandUsage.Inspection;
    }
}
