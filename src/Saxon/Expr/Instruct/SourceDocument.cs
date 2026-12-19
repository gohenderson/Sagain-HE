// Ported from net/sf/saxon/expr/instruct/SourceDocument.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr.Accum;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:source-document</c> (without streaming): it reads the document at a
/// URI and evaluates its body with the document node as the context item.
/// </summary>
/// <remarks>
/// The Java keeps the parse options; the port keeps the only ones it can apply, the space
/// stripping rule and the accumulators, given to the constructor; the other options exported
/// (line numbering, attribute defaults, DTD validation, XInclude) are the configuration's.
/// Not ported: <c>setUsedAccumulators</c> (the <see cref="Accumulators"/> setter, which the SEF
/// loader uses, does the same).
/// </remarks>
internal class SourceDocument : Instruction
{
    private readonly Operand _hrefOp;
    private readonly Operand _bodyOp;

    /// <summary>Makes the instruction.</summary>
    /// <param name="hrefExp">The document's URI.</param>
    /// <param name="body">What to evaluate with the document as the context item.</param>
    /// <param name="spaceStrippingRule">The rule for stripping whitespace text nodes, or null
    /// for the stylesheet's.</param>
    /// <param name="accumulators">The accumulators that apply to the document, or null.</param>
    public SourceDocument(Expression hrefExp, Expression body, ISpaceStrippingRule? spaceStrippingRule,
                          ISet<Accumulator>? accumulators)
    {
        _hrefOp = new Operand(this, hrefExp, OperandRole.SingleAtomic);
        _bodyOp = new Operand(this, body, new OperandRole(OperandRole.HasSpecialFocusRules, OperandUsage.Transmission));
        SpaceStrippingRule = spaceStrippingRule;
        Accumulators = accumulators;
    }

    /// <summary>The rule for stripping whitespace text nodes, or null for the stylesheet's.</summary>
    public ISpaceStrippingRule? SpaceStrippingRule { get; set; }

    /// <summary>The accumulators that apply to the document (<c>use-accumulators</c>), or null.</summary>
    public ISet<Accumulator>? Accumulators { get; set; }

    /// <inheritdoc/>
    public override string ExpressionName => "xsl:source-document";

    /// <summary>The document's URI.</summary>
    public Expression Href
    {
        get => _hrefOp.ChildExpression;
        set => _hrefOp.ChildExpression = value;
    }

    /// <summary>What is evaluated with the document as the context item.</summary>
    public Expression Body
    {
        get => _bodyOp.ChildExpression;
        set => _bodyOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => [_hrefOp, _bodyOp];

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _hrefOp.TypeCheck(visitor, contextInfo);
        static RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:stream/href", 0);
        var tc = visitor.Configuration.GetTypeChecker(false);
        Href = tc.StaticTypeCheck(Href, SequenceType.SingleString, Role, visitor);
        var newType = Configuration.MakeContextItemStaticInfo(NodeKindType.Document);
        _bodyOp.TypeCheck(visitor, newType);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var newType = Configuration.MakeContextItemStaticInfo(NodeKindType.Document);
        _hrefOp.Optimize(visitor, contextInfo);
        _bodyOp.Optimize(visitor, newType);
        return this;
    }

    /// <inheritdoc/>
    public override bool MayCreateNewNodes => !Body.HasSpecialProperty(StaticProperty.NoNodesNewlyCreated);

    /// <inheritdoc/>
    public override int ComputeDependencies()
    {
        var dependencies = 0;
        dependencies |= Href.Dependencies;
        dependencies |= Body.Dependencies & ~StaticProperty.DependsOnFocus;
        return dependencies;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        if ((Body.SpecialProperties & StaticProperty.AllNodesNewlyCreated) != 0)
        {
            return StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset;
        }
        return base.ComputeSpecialProperties();
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new SourceDocument(Href.Copy(rebindings), Body.Copy(rebindings), SpaceStrippingRule, Accumulators);
        exp.SetRetainedStaticContext(RetainedStaticContext);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SourceDocumentElaborator();

    // Reads the document and sets its accumulators; null if the resolver gave nothing.
    private INodeInfo? ReadDocument(string href, IXPathContext context)
    {
        var doc = DocumentFn.MakeDoc(href, StaticBaseUriString, true, context, false, SpaceStrippingRule);
        if (doc is not null && Accumulators is not null && context.Controller is XsltController controller)
        {
            controller.AccumulatorManager.SetApplicableAccumulators(doc.TreeInfo, Accumulators);
        }
        return doc;
    }

    /// <summary>Evaluates the instruction in push mode.</summary>
    /// <param name="output">The destination for the result.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public void Push(Event.IOutputter output, IXPathContext context)
    {
        var href = Href.EvaluateAsString(context).ToString();
        var doc = ReadDocument(href, context);
        if (doc is not null)
        {
            var c2 = context.NewMinorContext();
            c2.CurrentIterator = new ManualIterator(doc);
            Body.Process(output, c2);
        }
    }

    private sealed class SourceDocumentElaborator : PushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (SourceDocument)Expression;
            var hrefEval = expr.Href.MakeElaborator().ElaborateForString(false);
            var bodyPush = expr.Body.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                var href = hrefEval(context);
                var doc = expr.ReadDocument(href!, context);
                if (doc is not null)
                {
                    var c2 = context.NewMinorContext();
                    c2.CurrentIterator = new ManualIterator(doc);
                    return bodyPush(output, c2);
                }
                return null;
            };
        }
    }

    /// <summary>The name of the exported element.</summary>
    public virtual string ExportTag => "sourceDoc";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement(ExportTag, this);
        var parseOptions = Configuration.ParseOptions;
        var validation = parseOptions.SchemaValidationMode;
        if (validation != Validation.Skip && validation != Validation.ByType)
        {
            output.EmitAttribute("validation", validation);
        }
        var flags = "";
        if (SpaceStrippingRule is null)
        {
            flags += "s";
        }
        else if (ReferenceEquals(SpaceStrippingRule, AllElementsSpaceStrippingRule.Instance))
        {
            flags += "S";
        }
        if (parseOptions.IsLineNumbering)
        {
            flags += "l";
        }
        if (parseOptions.IsExpandAttributeDefaults)
        {
            flags += "a";
        }
        if (parseOptions.DtdValidationMode == Validation.Strict)
        {
            flags += "d";
        }
        if (parseOptions.IsXIncludeAware)
        {
            flags += "i";
        }
        output.EmitAttribute("flags", flags);
        if (Accumulators is { Count: > 0 })
        {
            var fsb = new System.Text.StringBuilder(256);
            foreach (var acc in Accumulators)
            {
                if (fsb.Length != 0)
                {
                    fsb.Append(' ');
                }
                fsb.Append(acc.AccumulatorName!.EQName);
            }
            output.EmitAttribute("accum", fsb.ToString());
        }
        output.SetChildRole("href");
        _hrefOp.ChildExpression.Export(output);
        output.SetChildRole("body");
        _bodyOp.ChildExpression.Export(output);
        output.EndElement();
    }
}
