// Ported from net/sf/saxon/expr/instruct/MessageInstr.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Query;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Type;
using Sagain.Value;
using NamespaceConstant = Sagain.Lib.NamespaceConstant;

namespace Sagain.Expr.Instruct;

/// <summary>An <c>xsl:message</c> or <c>xsl:assert</c> instruction, compiled.</summary>
/// <remarks>
/// Outside a transformation (with no <see cref="XsltController"/>), the message is serialized
/// to standard error, as in the Java. The message document is built as a tiny tree (the Java
/// asks the controller for a builder of its tree model).
/// </remarks>
internal class MessageInstr : Instruction
{
    private readonly Operand _selectOp;
    private readonly Operand _terminateOp;
    private readonly Operand _errorCodeOp;
    private bool _isAssert;

    /// <summary>Makes the instruction.</summary>
    /// <param name="select">The message's content.</param>
    /// <param name="terminate">The <c>terminate</c> attribute, as an expression giving a string.</param>
    /// <param name="errorCode">The <c>error-code</c> attribute, or null for <c>err:XTMM9000</c>.</param>
    public MessageInstr(Expression select, Expression terminate, Expression? errorCode)
    {
        errorCode ??= new StringLiteral("Q{" + NamespaceConstant.Err + "}XTMM9000");
        _selectOp = new Operand(this, select, OperandRole.SingleAtomic);
        _terminateOp = new Operand(this, terminate, OperandRole.SingleAtomic);
        _errorCodeOp = new Operand(this, errorCode, OperandRole.SingleAtomic);
    }

    /// <summary>The message's content.</summary>
    public Expression Select
    {
        get => _selectOp.ChildExpression;
        set => _selectOp.ChildExpression = value;
    }

    /// <summary>The <c>terminate</c> attribute.</summary>
    public Expression Terminate
    {
        get => _terminateOp.ChildExpression;
        set => _terminateOp.ChildExpression = value;
    }

    /// <summary>The <c>error-code</c> attribute.</summary>
    public Expression ErrorCode
    {
        get => _errorCodeOp.ChildExpression;
        set => _errorCodeOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(_selectOp, _terminateOp, _errorCodeOp);

    /// <summary>Marks the instruction as <c>xsl:assert</c>, which is skipped when assertions are disabled.</summary>
    /// <param name="isAssert">Whether it is <c>xsl:assert</c>.</param>
    public void SetIsAssert(bool isAssert) => _isAssert = isAssert;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new MessageInstr(Select.Copy(rebindings), Terminate.Copy(rebindings), ErrorCode.Copy(rebindings));
        // The Java's copy leaves isAssert out, so a copied xsl:assert acts as an xsl:message
        // (SAXON-BUGS.md, 129).
        exp._isAssert = _isAssert;
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => _isAssert ? StandardNames.XslAssert : StandardNames.XslMessage;

    /// <inheritdoc/>
    public override IItemType ItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrOne;

    /// <inheritdoc/>
    public override bool MayCreateNewNodes => true;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new MessageInstrElaborator();

    /// <summary>
    /// Evaluates an attribute that must be yes|true|1 or no|false|0, such as <c>terminate</c>.
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="terminate">The attribute's evaluator.</param>
    /// <param name="attName">The attribute's name, for the error message.</param>
    /// <param name="instr">The instruction's name, for the error message.</param>
    /// <exception cref="XPathException">XTDE0030, for any other value.</exception>
    public static bool EvaluateBooleanAvt(IXPathContext context, StringEvaluator terminate, string attName, string instr)
    {
        if (terminate is null)
        {
            throw new ArgumentNullException(nameof(terminate));
        }
        var term = Whitespace.Trim(terminate(context) ?? "");
        return term switch
        {
            "no" or "false" or "0" => false,
            "yes" or "true" or "1" => true,
            _ => throw new XPathException("The " + attName + " attribute of " + instr + " must be yes|true|1 or no|false|0")
                .WithXPathContext(context)
                .WithErrorCode("XTDE0030"),
        };
    }

    // Turns attribute and namespace nodes, and functions other than arrays, into text, since they
    // can't be children of the message's document node.
    private sealed class MessageAdapter(IOutputter next) : ProxyOutputter(next)
    {
        public override void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties)
        {
            try
            {
                base.Attribute(attName, typeCode, value, location, properties);
            }
            catch (XPathException)
            {
                Characters(StringView.Of(value), location, properties);
            }
        }

        public override void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties)
        {
            try
            {
                base.DeclareNamespace(prefix, namespaceUri, properties);
            }
            catch (XPathException)
            {
                Characters(namespaceUri.UnicodeString, Loc.None, properties);
            }
        }

        public override void Append(IItem item, ILocation location, int properties)
        {
            if (item is INodeInfo node)
            {
                var kind = node.NodeKind;
                if (kind is SaxonType.Attribute or SaxonType.Namespace)
                {
                    Characters(node.UnicodeStringValue, location, ReceiverOption.None);
                    return;
                }
            }
            else if (item is IFunctionItem f && !f.IsArray)
            {
                var representation = f.IsMap ? Err.Depict(item) : "Function " + Err.Depict(item);
                Characters(StringView.Of(representation), location, ReceiverOption.None);
                return;
            }
            NextOutputter.Append(item, location, properties);
        }
    }

    private sealed class MessageInstrElaborator : PushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (MessageInstr)Expression;
            var select = expr.Select.MakeElaborator().ElaborateForPush();
            var terminate = expr.Terminate.MakeElaborator().ElaborateForString(true);
            var errorCodeEval = expr.ErrorCode.MakeElaborator().ElaborateForString(true);
            return (_, context) =>
            {
                if (context.Controller is not XsltController controller)
                {
                    using var iter = expr.Select.Iterate(context);
                    QueryResult.SerializeSequence(iter, context.Configuration,
                        new UnicodeWriterToWriter(Console.Error), new SerializationProperties());
                    return null;
                }
                if (expr._isAssert && !controller.AssertionsEnabled)
                {
                    return null;
                }
                var abort = EvaluateBooleanAvt(context, terminate, "terminate", "xsl:message");
                string code;
                try
                {
                    code = errorCodeEval(context) ?? "";
                }
                catch (XPathException err)
                {
                    code = err.ErrorCodeQName?.EQName ?? "";
                }
                StructuredQName errorCode;
                try
                {
                    errorCode = StructuredQName.FromLexicalQName(code, false, StructuredQName.Qupl, expr.RetainedStaticContext);
                    if (errorCode.HasUri(NamespaceUri.Err) && errorCode.Prefix.Length == 0)
                    {
                        errorCode = new StructuredQName("err", NamespaceUri.Err, errorCode.LocalPart);
                    }
                }
                catch (XPathException)
                {
                    errorCode = new StructuredQName("err", NamespaceUri.Err, "XTMM9000");
                }
                controller.IncrementMessageCounter(errorCode);
                var builder = controller.MakeBuilder();
                builder.Durability = Durability.Temporary;
                var cco = new ComplexContentOutputter(builder);
                IOutputter rec = new MessageAdapter(cco);
                rec.Open();
                rec.StartDocument(abort ? ReceiverOption.Terminate : ReceiverOption.None);
                try
                {
                    Expression.DispatchTailCall(select(rec, context));
                }
                catch (XPathException e)
                {
                    var lineno = expr.Location.LineNumber;
                    rec.Append(new StringValue("Error " + e.ShowErrorCode()
                                               + " while evaluating xsl:message "
                                               + (lineno > 0 ? "at line " + lineno + " of " : "in ")
                                               + expr.Location.SystemId
                                               + ": " + e.Message));
                }
                rec.EndDocument();
                rec.Close();
                builder.Close();
                var content = builder.CurrentRoot!;
                var message = new Message(new Sagain.Api.XdmNode(content), new Sagain.Api.QName(errorCode), abort, expr.Location);
                try
                {
                    controller.MessageHandler(message);
                }
#pragma warning disable CA1031 // As in the Java, an error in the message handler is ignored
                catch (Exception)
                {
                }
#pragma warning restore CA1031
                var reason = "";
                if (!abort && message.Terminate)
                {
                    abort = true;
                    reason = "user-written message handler for ";
                }
                abort |= message.Terminate;
                if (abort)
                {
                    var te = new TerminationException(
                        "Processing terminated by " + reason + StandardDiagnostics.GetInstructionNameDefault(expr) +
                        " at line " + expr.Location.LineNumber +
                        " in " + StandardDiagnostics.AbbreviateLocationUriDefault(expr.Location.SystemId),
                        message);
                    te.SetLocation(expr.Location);
                    te.ErrorCodeQName = errorCode;
                    te.ErrorObject = content;
                    throw te;
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("message", this);
        output.SetChildRole("select");
        Select.Export(output);
        output.SetChildRole("terminate");
        Terminate.Export(output);
        output.SetChildRole("error");
        ErrorCode.Export(output);
        output.EndElement();
    }
}
