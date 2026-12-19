// Ported from net/sf/saxon/expr/instruct/ComputedAttribute.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>An instruction that constructs an attribute whose name is computed (XQuery's <c>attribute {name} {...}</c>).</summary>
internal sealed class ComputedAttribute : AttributeCreator
{
    private readonly Operand _nameOp;
    private Operand? _namespaceOp;

    /// <summary>Creates the instruction.</summary>
    /// <param name="attributeName">The expression that gives the name.</param>
    /// <param name="namespace">The expression that gives the namespace (XSLT), or null.</param>
    /// <param name="validationAction">The validation action (<see cref="Validation"/>).</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    /// <param name="allowNameAsQName">Whether the name may be an <c>xs:QName</c> (XQuery).</param>
    public ComputedAttribute(Expression attributeName, Expression? @namespace, int validationAction, ISimpleType? schemaType,
        bool allowNameAsQName)
    {
        _nameOp = new Operand(this, attributeName, OperandRole.SingleAtomic);
        if (@namespace is not null)
        {
            _namespaceOp = new Operand(this, @namespace, OperandRole.SingleAtomic);
        }
        SchemaType = schemaType;
        ValidationAction = validationAction;
        Options = ReceiverOption.None;
        IsAllowNameAsQName = allowNameAsQName;
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslAttribute;

    /// <summary>The expression that gives the name.</summary>
    public Expression NameExp
    {
        get => _nameOp.ChildExpression;
        set => _nameOp.ChildExpression = value;
    }

    /// <summary>The expression that gives the namespace, or null.</summary>
    public Expression? NamespaceExp => _namespaceOp?.ChildExpression;

    /// <summary>Sets the expression that gives the namespace.</summary>
    /// <param name="namespace">The expression, or null for no change.</param>
    public void SetNamespace(Expression? @namespace)
    {
        if (@namespace is not null)
        {
            if (_namespaceOp is null)
            {
                _namespaceOp = new Operand(this, @namespace, OperandRole.SingleAtomic);
            }
            else
            {
                _namespaceOp.ChildExpression = @namespace;
            }
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandSparseList(SelectOp, _nameOp, _namespaceOp);

    /// <summary>The namespaces in scope, for resolving a prefix in the name.</summary>
    public INamespaceResolver NamespaceResolver => RetainedStaticContext;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrOne;

    /// <summary>Whether the name may be an <c>xs:QName</c>.</summary>
    public bool IsAllowNameAsQName { get; }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        base.ComputeSpecialProperties() | StaticProperty.SingleDocumentNodeset;

    /// <inheritdoc/>
    public override void LocalTypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _nameOp.TypeCheck(visitor, contextItemType);
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        if (IsAllowNameAsQName)
        {
            NameExp = config.GetTypeChecker(false).StaticTypeCheck(NameExp, SequenceType.SingleAtomic,
                () => new RoleDiagnostic(RoleDiagnostic.Subexpression, "computed attribute/name", 0), visitor);
            var nameItemType = NameExp.ItemType;
            var maybeString = th.Relationship(nameItemType, BuiltInAtomicType.String) != Affinity.Disjoint ||
                              th.Relationship(nameItemType, BuiltInAtomicType.UntypedAtomic) != Affinity.Disjoint;
            var maybeQName = th.Relationship(nameItemType, BuiltInAtomicType.QName) != Affinity.Disjoint;
            if (!(maybeString || maybeQName))
            {
                throw new XPathException("The attribute name must be either an xs:string, an xs:QName, or untyped atomic")
                    .WithErrorCode("XPTY0004").AsTypeError().WithLocation(Location);
            }
        }
        else if (!th.IsSubType(NameExp.ItemType, BuiltInAtomicType.String))
        {
            NameExp = SystemFunction.MakeCall("string", RetainedStaticContext, NameExp);
        }
        _namespaceOp?.TypeCheck(visitor, contextItemType);
        if (Literal.IsAtomic(NameExp))
        {
            try
            {
                var val = (AtomicValue)((Literal)NameExp).GroundedValue;
                if (val is StringValue)
                {
                    var parts = NameChecker.CheckQNameParts(val.StringValue);
                    if (NamespaceExp is null)
                    {
                        var uri = NamespaceResolver.GetUriForPrefix(parts[0], false);
                        if (uri is null)
                        {
                            var message = "Prefix " + parts[0] + " has not been declared";
                            if (IsXslt)
                            {
                                throw new XPathException(message, "XTDE0860").AsStaticError();
                            }
                            throw new XPathException(message, "XQDY0074");
                        }
                        SetNamespace(new StringLiteral(uri.ToString()));
                    }
                }
            }
            catch (XPathException e)
            {
                if (e.ErrorCodeQName is null || e.HasErrorCode("FORG0001"))
                {
                    e.SetErrorCode(IsXslt ? "XTDE0850" : "XQDY0074");
                }
                throw e.MaybeWithLocation(Location).AsStaticError();
            }
        }
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var exp = base.Optimize(visitor, contextInfo);
        if (!ReferenceEquals(exp, this))
        {
            return exp;
        }
        if (NameExp is Literal && (NamespaceExp is null || NamespaceExp is Literal))
        {
            var context = visitor.StaticContext.MakeEarlyEvaluationContext();
            var nc = EvaluateNodeName(context)!;
            var fa = new FixedAttribute(nc, ValidationAction, SchemaType) { Select = Select };
            return fa;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new ComputedAttribute(NameExp.Copy(rebindings), NamespaceExp?.Copy(rebindings), ValidationAction, SchemaType,
            IsAllowNameAsQName);
        ExpressionTool.CopyLocationInfo(this, exp);
        exp.Select = Select.Copy(rebindings);
        exp.SetInstruction(IsInstruction);
        return exp;
    }

    /// <inheritdoc/>
    public override INodeName? EvaluateNodeName(IXPathContext context) =>
        ValidateNodeName(NameExp.EvaluateItem(context), context);

    private FingerprintedQName ValidateNodeName(IItem? nameValue, IXPathContext context)
    {
        var pool = context.NamePool;
        string prefix;
        string localName;
        NamespaceUri? uri = null;
        if (nameValue is StringValue)
        {
            var rawName = Whitespace.Trim(nameValue.StringValue);
            if (rawName.StartsWith("Q{", StringComparison.Ordinal) && IsAllowNameAsQName)
            {
                try
                {
                    var qn = StructuredQName.FromEQName(rawName);
                    prefix = "";
                    localName = qn.LocalPart;
                    uri = qn.NamespaceUri;
                }
                catch (ArgumentException e)
                {
                    throw new XPathException("Invalid EQName in computed attribute constructor: " + e.Message, "XQDY0074");
                }
                if (!NameChecker.IsValidNCName(localName))
                {
                    throw new XPathException("Local part of EQName in computed attribute constructor is invalid", "XQDY0074");
                }
            }
            else
            {
                try
                {
                    var parts = NameChecker.GetQNameParts(rawName);
                    prefix = parts[0];
                    localName = parts[1];
                }
                catch (QNameException)
                {
                    var err1 = new XPathException("Invalid attribute name: " + rawName, IsXslt ? "XTDE0850" : "XQDY0074", Location);
                    throw DynamicError(Location, err1, context);
                }
                if (rawName == "xmlns" && NamespaceExp is null)
                {
                    var err = new XPathException("Invalid attribute name: " + rawName, IsXslt ? "XTDE0855" : "XQDY0044", Location);
                    throw DynamicError(Location, err, context);
                }
                if (prefix == "xmlns")
                {
                    if (NamespaceExp is null)
                    {
                        var err = new XPathException("Invalid attribute name: " + rawName, IsXslt ? "XTDE0860" : "XQDY0044", Location);
                        throw DynamicError(Location, err, context);
                    }
                    prefix = "";
                }
            }
        }
        else if (nameValue is QNameValue qnv && IsAllowNameAsQName)
        {
            localName = qnv.LocalName;
            uri = qnv.NamespaceUri;
            if (localName == "xmlns" && uri.IsEmpty)
            {
                var err = new XPathException("Invalid attribute name: xmlns", "XQDY0044", Location);
                throw DynamicError(Location, err, context);
            }
            if (uri.IsEmpty)
            {
                prefix = "";
            }
            else
            {
                prefix = qnv.Prefix;
                if (prefix.Length == 0)
                {
                    prefix = pool.SuggestPrefixForUri(uri) ?? "ns0";
                }
                if (uri.Equals(NamespaceUri.Xml) != (prefix == "xml"))
                {
                    var message = prefix == "xml"
                        ? "When the prefix is 'xml', the namespace URI must be " + NamespaceConstant.Xml
                        : "When the namespace URI is " + NamespaceConstant.Xml + ", the prefix must be 'xml'";
                    var err = new XPathException(message, IsXslt ? "XTDE0835" : "XQDY0044", Location);
                    throw DynamicError(Location, err, context);
                }
            }
            if (prefix == "xmlns")
            {
                var err = new XPathException("Invalid attribute namespace: http://www.w3.org/2000/xmlns/", "XQDY0044", Location);
                throw DynamicError(Location, err, context);
            }
        }
        else
        {
            var err = new XPathException("Attribute name must be either a string or a QName", "XPTY0004", Location).AsTypeError();
            throw DynamicError(Location, err, context);
        }
        if (NamespaceExp is null && uri is null)
        {
            if (prefix.Length == 0)
            {
                uri = NamespaceUri.Null;
            }
            else
            {
                uri = RetainedStaticContext.GetUriForPrefix(prefix, false);
                if (uri is null)
                {
                    var err = new XPathException("Undeclared prefix in attribute name: " + prefix, IsXslt ? "XTDE0860" : "XQDY0074", Location);
                    throw DynamicError(Location, err, context);
                }
            }
        }
        else
        {
            if (uri is null)
            {
                if (NamespaceExp is StringLiteral sl)
                {
                    uri = NamespaceUri.Of(sl.Stringify());
                }
                else
                {
                    uri = NamespaceUri.Of(NamespaceExp!.EvaluateAsString(context).ToString());
                    if (!Lib.StandardUriChecker.Instance.IsValidUri(uri.ToString()))
                    {
                        var de = new XPathException("The value of the namespace attribute must be a valid URI", "XTDE0865", Location);
                        throw DynamicError(Location, de, context);
                    }
                }
            }
            if (uri.IsEmpty)
            {
                prefix = "";
            }
            else if (prefix.Length == 0)
            {
                prefix = pool.SuggestPrefixForUri(uri) ?? "ns0";
            }
        }
        if (uri.Equals(NamespaceUri.Xmlns))
        {
            var err = new XPathException("Cannot create attribute in namespace " + uri, IsXslt ? "XTDE0865" : "XQDY0044", Location);
            throw DynamicError(Location, err, context);
        }
        return new FingerprintedQName(prefix, uri, localName);
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        var node = base.EvaluateItem(context);
        ValidateOrphanAttribute((Orphan)node!, context);
        return node;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ComputedAttributeElaborator();

    private sealed class ComputedAttributeElaborator : SimpleNodePushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ComputedAttribute)Expression;
            var loc = expr.Location;
            var options = expr.Options;
            var nameEval = expr.NameExp.MakeElaborator().ElaborateForItem();
            if (expr.SchemaType is not null || expr.ValidationAction == Validation.Strict || expr.ValidationAction == Validation.Lax)
            {
                var contentEval = expr.Select.MakeElaborator().ElaborateForUnicodeString(true);
                return (output, context) =>
                {
                    var name = expr.ValidateNodeName(nameEval(context), context);
                    var content = contentEval(context)!;
                    var ann = expr.Validate(name, content, context);
                    if (name.Equals(StandardNames.XmlIdName))
                    {
                        content = Whitespace.CollapseWhitespace(content);
                    }
                    try
                    {
                        output.Attribute(name, ann, content.ToString(), loc, options);
                    }
                    catch (XPathException err) when (StackGuard.PassOn(DynamicError(loc, err, context)))
                    {
                        throw;
                    }
                    return null;
                };
            }
            var stringEval = expr.Select.MakeElaborator().ElaborateForString(true);
            return (output, context) =>
            {
                var name = expr.ValidateNodeName(nameEval(context), context);
                var content = stringEval(context)!;
                if (name.Equals(StandardNames.XmlIdName))
                {
                    content = Whitespace.CollapseWhitespace(content);
                }
                try
                {
                    output.Attribute(name, BuiltInAtomicType.UntypedAtomic, content, loc, options);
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
            var expr = (ComputedAttribute)Expression;
            if (expr.SchemaType is not null || expr.ValidationAction == Validation.Strict || expr.ValidationAction == Validation.Lax)
            {
                var superEval = base.ElaborateForItem();
                return context =>
                {
                    var o = (Orphan)superEval(context)!;
                    expr.ValidateOrphanAttribute(o, context);
                    return o;
                };
            }
            return base.ElaborateForItem();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("compAtt", this);
        if (ValidationAction != Validation.Skip)
        {
            output.EmitAttribute("validation", Validation.Describe(ValidationAction));
        }
        if (SchemaType is { } type)
        {
            output.EmitAttribute("type", type.StructuredQName);
        }
        if (IsLocal)
        {
            output.EmitAttribute("flags", "l");
        }
        output.SetChildRole("name");
        NameExp.Export(output);
        if (NamespaceExp is not null)
        {
            output.SetChildRole("namespace");
            NamespaceExp.Export(output);
        }
        output.SetChildRole("select");
        Select.Export(output);
        output.EndElement();
    }
}
