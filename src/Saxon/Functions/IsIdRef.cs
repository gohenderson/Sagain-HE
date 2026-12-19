// Ported from net/sf/saxon/functions/IsIdRef.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The internal function <c>saxon:is-idref()</c>: whether the context item is a node of type
/// IDREF or IDREFS. It's the predicate of the key that <c>fn:idref()</c> uses.
/// </summary>
/// <remarks>
/// The Java makes it an integrated extension function, called through
/// <c>IntegratedFunctionLibrary</c>; extension functions aren't ported, so here it is a plain
/// expression with the same behaviour. It's never visible to users.
/// </remarks>
internal sealed class IsIdRef : Expression
{
    /// <summary>The function's name.</summary>
    public static StructuredQName FunctionQName { get; } = new("", NamespaceUri.Saxon, "is-idref");

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnContextItem;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod | EffectiveBooleanValueMethod;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var e = new IsIdRef();
        ExpressionTool.CopyLocationInfo(this, e);
        return e;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is IsIdRef;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => FunctionQName.GetHashCode();

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) =>
        (context ?? throw new ArgumentNullException(nameof(context))).ContextItem is INodeInfo node && node.IsIdref;

    /// <inheritdoc/>
    public override string ToString() => "saxon:is-idref()";

    /// <inheritdoc/>
    /// <remarks>Written as the Java's integrated function call is.</remarks>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("ifCall", this);
        output.EmitAttribute("name", FunctionQName);
        output.EmitAttribute("type", SequenceType.SingleBoolean.ToAlphaCode());
        output.EndElement();
    }
}
