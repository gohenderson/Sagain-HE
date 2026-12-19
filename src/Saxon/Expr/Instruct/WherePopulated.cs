// Ported from net/sf/saxon/expr/instruct/WherePopulated.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:where-populated</c>: its content's result, without the items deemed
/// empty (see <see cref="IsDeemedEmpty"/>).
/// </summary>
/// <remarks>Streaming isn't ported.</remarks>
internal class WherePopulated : UnaryExpression
{
    /// <summary>Makes the instruction.</summary>
    /// <param name="base">Its content.</param>
    public WherePopulated(Expression @base)
        : base(@base)
    {
    }

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected override OperandRole OperandRole => new(0, OperandUsage.Transmission);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new WherePopulated(BaseExpression.Copy(rebindings));

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | ProcessMethod;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => base.ComputeCardinality() | StaticProperty.AllowsZero;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        new ItemMappingIterator(BaseExpression.Iterate(context), FilterItem);

    /// <summary>The item, or null if it is deemed empty (Java <c>mapItem</c>).</summary>
    /// <param name="item">The item.</param>
    public static IItem? FilterItem(IItem item) => IsDeemedEmpty(item) ? null : item;

    /// <summary>
    /// Whether an item is deemed empty: a document or element node with no children; another
    /// node, a string or a binary value whose string value is empty; an empty map; or an array
    /// whose members hold only items deemed empty.
    /// </summary>
    /// <param name="item">The item.</param>
    public static bool IsDeemedEmpty(IItem item)
    {
        switch (item)
        {
            case INodeInfo node:
                return node.NodeKind is SaxonType.Document or SaxonType.Element
                    ? !node.HasChildNodes
                    : node.UnicodeStringValue.Length == 0;
            case StringValue or HexBinaryValue or Base64BinaryValue:
                return item.UnicodeStringValue.Length == 0;
            case MapItem map:
                return map.IsEmpty;
            case ArrayItem array:
                foreach (var value in array.Members())
                {
                    for (var i = 0; i < value.Length; i++)
                    {
                        if (!IsDeemedEmpty(value.ItemAt(i)!))
                        {
                            return false;
                        }
                    }
                }
                return true;
            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public override string ExpressionName => "wherePop";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new WherePopulatedElaborator();

    private sealed class WherePopulatedElaborator : PushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (WherePopulated)Expression;
            var basePush = expr.BaseExpression.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                var filter = new WherePopulatedOutputter(output);
                Expression.DispatchTailCall(basePush(filter, context));
                return null;
            };
        }

        public override PullEvaluator ElaborateForPull()
        {
            var expr = (WherePopulated)Expression;
            var basePull = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => new ItemMappingIterator(basePull(context), FilterItem);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("condCont", this);
        BaseExpression.Export(output);
        output.EndElement();
    }
}
