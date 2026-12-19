// Ported from net/sf/saxon/expr/CastingExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>The base class of <c>cast as</c> and <c>castable as</c>.</summary>
/// <remarks>
/// The Java's <c>simplify</c> rejects types that need XSD 1.1 when the configuration is set to
/// XSD 1.0; the port has no XSD 1.0 setting (Saxon's default is 1.1), so that check is left out.
/// </remarks>
internal abstract class CastingExpression : UnaryExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="source">The operand.</param>
    /// <param name="target">The target type.</param>
    /// <param name="allowEmpty">Whether an empty operand is allowed (the <c>?</c> after the type).</param>
    protected CastingExpression(Expression source, IAtomicType target, bool allowEmpty)
        : base(source)
    {
        AllowsEmpty = allowEmpty;
        TargetType = target ?? throw new ArgumentNullException(nameof(target));
        TargetPrimitiveType = (IAtomicType)target.PrimitiveItemType;
    }

    /// <summary>The primitive type of the target type.</summary>
    public IAtomicType TargetPrimitiveType { get; }

    /// <summary>The target type.</summary>
    public IAtomicType TargetType { get; set; }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SingleAtomic;

    /// <summary>Whether an empty operand is allowed.</summary>
    public bool AllowsEmpty { get; set; }

    /// <summary>Whether the operand is a string literal (which allows more casts, such as to QName).</summary>
    public bool IsOperandIsStringLiteral { get; set; }

    /// <summary>The converter chosen statically, if any.</summary>
    public Converter? Converter { get; protected set; }

    /// <summary>The namespace resolver, for casts to QName.</summary>
    public INamespaceResolver NamespaceResolver => RetainedStaticContext;

    /// <inheritdoc/>
    public override int IntrinsicDependencies =>
        TargetType.IsNamespaceSensitive ? StaticProperty.DependsOnStaticContext : 0;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        BaseExpression = BaseExpression.Simplify();
        return this;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated;

    /// <summary>Writes the cast or castable expression, as an element with the given name.</summary>
    /// <param name="output">The presenter.</param>
    /// <param name="elemName">The element's name.</param>
    protected void Export(ExpressionPresenter output, string elemName)
    {
        output.StartElement(elemName, this);
        var card = AllowsEmpty ? StaticProperty.AllowsZeroOrOne : StaticProperty.ExactlyOne;
        var st = SequenceType.MakeSequenceType(TargetType, card);
        output.EmitAttribute("flags", "a" + (AllowsEmpty ? "e" : ""));
        output.EmitAttribute("as", st.ToAlphaCode());
        BaseExpression.Export(output);
        output.EndElement();
    }
}
