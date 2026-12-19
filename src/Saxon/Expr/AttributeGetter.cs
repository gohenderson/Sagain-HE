// Ported from net/sf/saxon/expr/AttributeGetter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// <c>data(@name)</c> for untyped nodes: gets an attribute's value of the context item as an
/// <c>xs:untypedAtomic</c> without making a node. The optimizer makes it from an atomizer over
/// an attribute step.
/// </summary>
/// <remarks>The Java reads a tiny-tree element's attribute by fingerprint; the port asks every
/// element by namespace and local name (<see cref="INodeInfo.GetAttributeValue"/>), which gives
/// the same value.</remarks>
internal sealed class AttributeGetter : Expression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="attributeName">The attribute's name.</param>
    public AttributeGetter(FingerprintedQName attributeName) => AttributeName = attributeName;

    /// <summary>The attribute's name.</summary>
    public FingerprintedQName AttributeName { get; }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.UntypedAtomic;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrOne;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnContextItem;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new AttributeGetter(AttributeName);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override UnicodeString EvaluateAsString(IXPathContext context) =>
        MakeElaborator().ElaborateForUnicodeString(true)(context)!;

    /// <inheritdoc/>
    public override string ExpressionName => "attGetter";

    /// <inheritdoc/>
    public override string ToShortString() => "@" + AttributeName.DisplayName;

    /// <inheritdoc/>
    public override string ToString() => "data(@" + AttributeName.DisplayName + ")";

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is AttributeGetter ag && ag.AttributeName.Equals(AttributeName);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 83571 ^ AttributeName.GetHashCode();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AttributeGetterElaborator();

    /// <summary>The elaborator for an attribute getter.</summary>
    public sealed class AttributeGetterElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var exp = (AttributeGetter)Expression;
            var uri = exp.AttributeName.NamespaceUri;
            var local = exp.AttributeName.LocalPart;
            return context =>
            {
                var node = (INodeInfo)context.ContextItem!;
                if (node.NodeKind == SaxonType.Element)
                {
                    var val = node.GetAttributeValue(uri, local);
                    if (val is not null)
                    {
                        return new StringValue(val, BuiltInAtomicType.UntypedAtomic);
                    }
                }
                return null;
            };
        }

        /// <inheritdoc/>
        public override StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
        {
            var expr = (AttributeGetter)Expression;
            var uri = expr.AttributeName.NamespaceUri;
            var local = expr.AttributeName.LocalPart;
            return context =>
            {
                var item = context.ContextItem;
                if (item is not INodeInfo node)
                {
                    expr.TypeError("The context item for @" + expr.AttributeName.DisplayName + " is not a node",
                        "XPDY0002", context);
                    return null;
                }
                if (node.NodeKind == SaxonType.Element)
                {
                    return HandlePossiblyNullString(node.GetAttributeValue(uri, local), zeroLengthWhenAbsent);
                }
                return zeroLengthWhenAbsent ? "" : null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("attVal", this);
        output.EmitAttribute("name", AttributeName.StructuredQName);
        output.EndElement();
    }
}
