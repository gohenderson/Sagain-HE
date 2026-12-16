// Ported from net/sf/saxon/expr/instruct/NamespaceConstructor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>An instruction that constructs a namespace node (XQuery's <c>namespace prefix {...}</c>, XSLT's <c>xsl:namespace</c>).</summary>
internal class NamespaceConstructor : SimpleNodeConstructor
{
    private readonly Operand _nameOp;

    /// <summary>Creates the instruction.</summary>
    /// <param name="name">The expression that gives the prefix.</param>
    public NamespaceConstructor(Expression name)
    {
        _nameOp = new Operand(this, name, OperandRole.SingleAtomic);
    }

    /// <summary>The expression that gives the prefix.</summary>
    public Expression NameExp
    {
        get => _nameOp.ChildExpression;
        set => _nameOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(SelectOp, _nameOp);

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslNamespace;

    /// <inheritdoc/>
    public override IItemType ItemType => NodeKindType.Namespace;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override void LocalTypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var env = visitor.StaticContext;
        _nameOp.TypeCheck(visitor, contextItemType);
        NameExp = env.Configuration.GetTypeChecker(false).StaticTypeCheck(NameExp, SequenceType.OptionalAtomic,
            () => new RoleDiagnostic(RoleDiagnostic.Instruction, "xsl:namespace/name", 0), visitor);
        AdoptChildExpression(NameExp);
        if (NameExp is Literal)
        {
            EvaluatePrefix(env.MakeEarlyEvaluationContext());
        }
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new NamespaceConstructor(NameExp.Copy(rebindings)) { Select = Select.Copy(rebindings) };
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override INodeName? EvaluateNodeName(IXPathContext context) => new NoNamespaceName(EvaluatePrefix(context));

    private string EvaluatePrefix(IXPathContext context)
    {
        var value = (AtomicValue?)NameExp.EvaluateItem(context);
        if (value is null)
        {
            return "";
        }
        if (value is not StringValue || value is AnyUriValue)
        {
            var err = new XPathException("Namespace prefix is not an xs:string or xs:untypedAtomic", "XPTY0004", Location).AsTypeError();
            throw DynamicError(Location, err, context);
        }
        return CheckPrefix(Whitespace.Trim(value.StringValue), context);
    }

    /// <summary>Checks a prefix: empty or an NCName, and not "xmlns".</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The prefix, trimmed.</returns>
    /// <exception cref="XPathException">The prefix isn't allowed.</exception>
    public string CheckPrefix(string prefix, IXPathContext context)
    {
        prefix = Whitespace.Trim(prefix ?? throw new ArgumentNullException(nameof(prefix)));
        if (!(prefix.Length == 0 || NameChecker.IsValidNCName(prefix)))
        {
            var err = new XPathException("Namespace prefix is invalid: " + prefix, IsXslt ? "XTDE0920" : "XQDY0074", Location);
            throw DynamicError(Location, err, context);
        }
        if (prefix == "xmlns")
        {
            var err = new XPathException("Namespace prefix 'xmlns' is not allowed", IsXslt ? "XTDE0920" : "XQDY0101", Location);
            throw DynamicError(Location, err, context);
        }
        return prefix;
    }

    /// <inheritdoc/>
    public override void ProcessValue(UnicodeString value, IOutputter output, IXPathContext context)
    {
        var prefix = EvaluatePrefix(context);
        var uri = (value ?? throw new ArgumentNullException(nameof(value))).ToString();
        CheckPrefixAndUri(prefix, uri, context);
        (output ?? throw new ArgumentNullException(nameof(output))).DeclareNamespace(prefix, NamespaceUri.Of(uri), ReceiverOption.RejectDuplicates);
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        var node = (INodeInfo)base.EvaluateItem(context)!;
        CheckPrefixAndUri(node.LocalPart, node.StringValue, context);
        return node;
    }

    private void CheckPrefixAndUri(string prefix, string uri, IXPathContext context)
    {
        if (prefix == "xml" != (uri == NamespaceConstant.Xml))
        {
            var err = new XPathException("Namespace prefix 'xml' and namespace uri " + NamespaceConstant.Xml +
                                         " must only be used together", IsXslt ? "XTDE0925" : "XQDY0101", Location);
            throw DynamicError(Location, err, context);
        }
        if (uri.Length == 0)
        {
            var err = new XPathException("Namespace URI is an empty string", IsXslt ? "XTDE0930" : "XQDY0101", Location);
            throw DynamicError(Location, err, context);
        }
        if (uri == NamespaceConstant.Xmlns)
        {
            var err = new XPathException("A namespace node cannot have the reserved namespace " +
                                         NamespaceConstant.Xmlns, IsXslt ? "XTDE0905" : "XQDY0101", Location);
            throw DynamicError(Location, err, context);
        }
        if (context.Configuration.XsdVersion == Configuration.Xsd10 && // W3C bug 30180
            !Lib.StandardUriChecker.Instance.IsValidUri(uri))
        {
            var err = new XPathException("The string value of the constructed namespace node must be a valid URI", "XTDE0905", Location);
            throw DynamicError(Location, err, context);
        }
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NamespaceConstructorElaborator();

    private sealed class NamespaceConstructorElaborator : SimpleNodePushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (NamespaceConstructor)Expression;
            var loc = expr.Location;
            var literalPrefix = expr.NameExp is StringLiteral np ? np.Stringify() : null;
            // The Java drops the prefix CheckPrefix returns, so surrounding whitespace is kept:
            // SAXON-BUGS.md, 70.
            var literalUri = expr.Select is StringLiteral su ? NamespaceUri.Of(su.Stringify()) : null;
            if (literalPrefix is not null && literalUri is not null)
            {
                try
                {
                    literalPrefix = expr.CheckPrefix(literalPrefix, Configuration.ConversionContext);
                    expr.CheckPrefixAndUri(literalPrefix, literalUri.ToString(), Configuration.ConversionContext);
                }
                catch (XPathException e)
                {
                    return (output, context) => throw e;
                }
                return (output, context) =>
                {
                    output.DeclareNamespace(literalPrefix, literalUri, ReceiverOption.RejectDuplicates);
                    return null;
                };
            }
            var nameEval = expr.NameExp.MakeElaborator().ElaborateForString(true);
            var contentEval = expr.Select.MakeElaborator().ElaborateForString(true);
            return (output, context) =>
            {
                var prefix = expr.CheckPrefix(nameEval(context)!, context);
                var uri = contentEval(context)!;
                expr.CheckPrefixAndUri(prefix, uri, context);
                try
                {
                    output.DeclareNamespace(prefix, NamespaceUri.Of(uri), ReceiverOption.RejectDuplicates);
                }
                catch (XPathException err) when (StackGuard.PassOn(DynamicError(loc, err, context)))
                {
                    throw;
                }
                return null;
            };
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (NamespaceConstructor)Expression;
            var literalPrefix = expr.NameExp is StringLiteral np ? np.Stringify() : null;
            // The Java drops the prefix CheckPrefix returns, so surrounding whitespace is kept:
            // SAXON-BUGS.md, 70.
            var literalUri = expr.Select is StringLiteral su ? NamespaceUri.Of(su.Stringify()) : null;
            if (literalPrefix is not null && literalUri is not null)
            {
                try
                {
                    literalPrefix = expr.CheckPrefix(literalPrefix, Configuration.ConversionContext);
                    expr.CheckPrefixAndUri(literalPrefix, literalUri.ToString(), Configuration.ConversionContext);
                }
                catch (XPathException e)
                {
                    return context => throw e;
                }
                return context => MakeNode(context, literalPrefix, StringView.Tidy(literalUri.ToString()));
            }
            var nameEval = expr.NameExp.MakeElaborator().ElaborateForString(true);
            var contentEval = expr.Select.MakeElaborator().ElaborateForUnicodeString(true);
            return context =>
            {
                var prefix = expr.CheckPrefix(nameEval(context)!, context);
                var uri = contentEval(context)!;
                expr.CheckPrefixAndUri(prefix, uri.ToString(), context);
                return MakeNode(context, prefix, uri);
            };
        }

        private static Orphan MakeNode(IXPathContext context, string prefix, UnicodeString uri)
        {
            var o = new Orphan(context.Configuration);
            o.SetNodeKind(SaxonType.Namespace);
            o.SetStringValue(uri);
            if (prefix.Length != 0)
            {
                o.SetNodeName(new NoNamespaceName(prefix));
            }
            return o;
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("namespace", this);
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
