// Ported from net/sf/saxon/expr/instruct/ProcessingInstruction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// An instruction that constructs a processing instruction (XQuery's
/// <c>processing-instruction name {...}</c>, XSLT's <c>xsl:processing-instruction</c>).
/// </summary>
internal class ProcessingInstruction : SimpleNodeConstructor
{
    private static readonly UnicodeString PiTerminator = new Twine8(StringConstants.PiEnd.ToArray());
    private readonly Operand _nameOp;

    /// <summary>Creates the instruction.</summary>
    /// <param name="name">The expression that gives the name.</param>
    public ProcessingInstruction(Expression name)
    {
        _nameOp = new Operand(this, name, OperandRole.SingleAtomic);
    }

    /// <summary>The expression that gives the name.</summary>
    public Expression NameExp
    {
        get => _nameOp.ChildExpression;
        set => _nameOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(SelectOp, _nameOp);

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslProcessingInstruction;

    /// <inheritdoc/>
    public override IItemType ItemType => NodeKindType.ProcessingInstruction;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new ProcessingInstruction(NameExp.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        exp.Select = Select.Copy(rebindings);
        return exp;
    }

    /// <inheritdoc/>
    public override void LocalTypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var env = visitor.StaticContext;
        _nameOp.TypeCheck(visitor, contextItemType);
        NameExp = visitor.Configuration.GetTypeChecker(false).StaticTypeCheck(NameExp, SequenceType.SingleAtomic,
            () => new RoleDiagnostic(RoleDiagnostic.Instruction, "xsl:processing-instruction/name", 0), visitor);
        var nameExp = NameExp;
        AdoptChildExpression(nameExp);
        if (nameExp is Literal { GroundedValue: AtomicValue val })
        {
            CheckName(val, env.MakeEarlyEvaluationContext());
        }
        if (Select is StringLiteral sl)
        {
            var s = sl.UnicodeString;
            var s2 = CheckContent(s, env.MakeEarlyEvaluationContext());
            if (!s2.Equals(s))
            {
                Select = new StringLiteral(s2);
            }
        }
    }

    /// <inheritdoc/>
    public override int ComputeDependencies() => NameExp.Dependencies | base.ComputeDependencies();

    /// <inheritdoc/>
    public override void ProcessValue(UnicodeString value, IOutputter output, IXPathContext context)
    {
        var expandedName = EvaluateName(context);
        var data = CheckContent(value, context);
        (output ?? throw new ArgumentNullException(nameof(output))).ProcessingInstruction(expandedName, data, Location, ReceiverOption.None);
    }

    /// <inheritdoc/>
    public override UnicodeString CheckContent(UnicodeString data, IXPathContext context)
    {
        if (IsXslt)
        {
            return CheckContentXslt(data);
        }
        try
        {
            return CheckContentXQuery(data);
        }
        catch (XPathException err) when (StackGuard.PassOn(err.WithLocation(Location).WithXPathContext(context)))
        {
            throw;
        }
    }

    /// <summary>Makes a processing instruction's data valid, as XSLT does: a space inside each "?>", and no leading whitespace.</summary>
    /// <param name="data">The data.</param>
    public static UnicodeString CheckContentXslt(UnicodeString data)
    {
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }
        long hh;
        while ((hh = data.IndexOf(PiTerminator, 0)) >= 0)
        {
            data = data.Substring(0, hh + 1).Concat(StringConstants.SingleSpace.Concat(data.Substring(hh + 1)));
        }
        return Whitespace.RemoveLeadingWhitespace(data);
    }

    /// <summary>Checks a processing instruction's data, as XQuery does, removing leading whitespace.</summary>
    /// <param name="data">The data.</param>
    /// <exception cref="XPathException">It contains "?>" (XQDY0026).</exception>
    public static UnicodeString CheckContentXQuery(UnicodeString data)
    {
        if ((data ?? throw new ArgumentNullException(nameof(data))).IndexOf(PiTerminator, 0) >= 0)
        {
            throw new XPathException("Invalid characters (?>) in processing instruction", "XQDY0026");
        }
        return Whitespace.RemoveLeadingWhitespace(data);
    }

    /// <inheritdoc/>
    public override INodeName? EvaluateNodeName(IXPathContext context) => new NoNamespaceName(EvaluateName(context));

    private string EvaluateName(IXPathContext context)
    {
        var av = (AtomicValue?)NameExp.EvaluateItem(context);
        if (av is StringValue && av is not AnyUriValue)
        {
            return CheckName(av, context);
        }
        var e = new XPathException("Processing instruction name is not a string")
            .WithXPathContext(context)
            .WithErrorCode("XPTY0004");
        throw DynamicError(Location, e, context);
    }

    /// <summary>Checks a processing instruction's name: a string that is an NCName and not "xml".</summary>
    /// <param name="name">The name.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The name, trimmed.</returns>
    /// <exception cref="XPathException">The name isn't allowed.</exception>
    public string CheckName(AtomicValue? name, IXPathContext context)
    {
        if (name is StringValue && name is not AnyUriValue)
        {
            var expandedName = Whitespace.Trim(name.StringValue);
            if (!NameChecker.IsValidNCName(expandedName))
            {
                var e = new XPathException("Processing instruction name " + Err.Wrap(expandedName) + " is not a valid NCName")
                    .WithXPathContext(context)
                    .WithErrorCode(IsXslt ? "XTDE0890" : "XQDY0041");
                throw DynamicError(Location, e, context);
            }
            if (string.Equals(expandedName, "xml", StringComparison.OrdinalIgnoreCase))
            {
                var e = new XPathException("Processing instructions cannot be named 'xml' in any combination of upper/lower case")
                    .WithXPathContext(context)
                    .WithErrorCode(IsXslt ? "XTDE0890" : "XQDY0064");
                throw DynamicError(Location, e, context);
            }
            return expandedName;
        }
        var err = new XPathException("Processing instruction name " + Err.Wrap(name?.UnicodeStringValue) +
                                     " is not of type xs:string or xs:untypedAtomic")
            .WithXPathContext(context)
            .WithErrorCode("XPTY0004")
            .AsTypeError();
        throw DynamicError(Location, err, context);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ProcessingInstructionElaborator();

    private sealed class ProcessingInstructionElaborator : SimpleNodePushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ProcessingInstruction)Expression;
            var loc = expr.Location;
            var contentEval = expr.Select.MakeElaborator().ElaborateForUnicodeString(true);
            var nameEval = expr.NameExp.MakeElaborator().ElaborateForItem();
            if (expr.IsXslt)
            {
                return (output, context) =>
                {
                    var checkedName = expr.CheckName((StringValue?)nameEval(context), context);
                    var content = CheckContentXslt(contentEval(context)!);
                    output.ProcessingInstruction(checkedName, content, loc, ReceiverOption.None);
                    return null;
                };
            }
            return (output, context) =>
            {
                var checkedName = expr.CheckName((AtomicValue?)nameEval(context), context);
                // The Java drops the checked data, so leading whitespace is kept: SAXON-BUGS.md, 69.
                var content = CheckContentXQuery(contentEval(context)!);
                output.ProcessingInstruction(checkedName, content, loc, ReceiverOption.None);
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("procInst", this);
        if (IsLocal)
        {
            output.EmitAttribute("flags", "l");
        }
        output.SetChildRole("name");
        NameExp.Export(output);
        output.SetChildRole("select");
        Select.Export(output);
        output.EndElement();
    }
}
