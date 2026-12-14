// Ported from net/sf/saxon/expr/instruct/ComputedElement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;
using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Pattern.QName;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Expr.Instruct;

/// <summary>An instruction that creates an element whose name is computed: XQuery's
/// <c>element {name} {...}</c>, or <c>xsl:element</c>.</summary>
/// <remarks>The Java has the name computation twice, in <c>getElementName</c> (used by
/// streaming) and in the push elaborator; the port has the elaborator's only. Not ported: the
/// schema-aware parts and export.</remarks>
internal class ComputedElement : ElementCreator
{
    private readonly Operand _nameOp;
    private Operand? _namespaceOp;
    private IItemType? _itemType;

    /// <summary>Creates the instruction.</summary>
    /// <param name="elementName">The expression giving the name.</param>
    /// <param name="namespace">The expression giving the namespace URI (XSLT), or null.</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    /// <param name="validation">The validation mode.</param>
    /// <param name="inheritNamespaces">Whether children inherit the element's namespaces.</param>
    /// <param name="allowQName">Whether the name may be an <c>xs:QName</c> (XQuery).</param>
    public ComputedElement(Expression elementName, Expression? @namespace, ISchemaType? schemaType,
                           int validation, bool inheritNamespaces, bool allowQName)
    {
        _nameOp = new Operand(this, elementName, OperandRole.SingleAtomic);
        if (@namespace is not null)
        {
            _namespaceOp = new Operand(this, @namespace, OperandRole.SingleAtomic);
        }
        SetValidationAction(validation, schemaType);
        IsPreservingTypes = schemaType is null && validation == Validation.Preserve;
        IsBequeathNamespacesToChildren = inheritNamespaces;
        IsAllowNameAsQName = allowQName;
    }

    /// <summary>The expression giving the name.</summary>
    public Expression NameExp
    {
        get => _nameOp.ChildExpression;
        protected set => _nameOp.ChildExpression = value;
    }

    /// <summary>The expression giving the namespace URI, or null.</summary>
    public Expression? NamespaceExp
    {
        get => _namespaceOp?.ChildExpression;
        protected set
        {
            if (_namespaceOp is null)
            {
                _namespaceOp = new Operand(this, value!, OperandRole.SingleAtomic);
            }
            else
            {
                _namespaceOp.ChildExpression = value!;
            }
        }
    }

    /// <summary>Whether the name may be an <c>xs:QName</c>.</summary>
    public bool IsAllowNameAsQName { get; }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandSparseList(ContentOp, _nameOp, _namespaceOp);

    /// <summary>The namespaces in scope, for prefixes in the name.</summary>
    public INamespaceResolver NamespaceResolver => RetainedStaticContext;

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslElement;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        NameExp = NameExp.Simplify();
        if (NamespaceExp is not null)
        {
            NamespaceExp = NamespaceExp.Simplify();
        }
        var config = Configuration;
        var schemaAware = PackageData.IsSchemaAware;
        IsPreservingTypes |= !schemaAware;
        if (SchemaType is not null)
        {
            throw new NotSupportedException("Validating a constructed element needs a schema (Saxon-EE)");
        }
        if (ValidationAction == Validation.Strip || !schemaAware)
        {
            _itemType = new NamedXNodeType(SaxonType.Element, AnyQNameTest.Instance, Untyped.Instance, false, config);
        }
        else
        {
            _itemType = NodeKindType.Element;
        }
        return base.Simplify();
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        base.TypeCheck(visitor, contextInfo);
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        if (IsAllowNameAsQName)
        {
            NameExp = config.GetTypeChecker(false).StaticTypeCheck(NameExp, SequenceType.SingleAtomic,
                () => new RoleDiagnostic(RoleDiagnostic.Subexpression, "computed element/name", 0), visitor);
            var supplied = NameExp.ItemType;
            if (th.Relationship(supplied, BuiltInAtomicType.String) == Affinity.Disjoint &&
                th.Relationship(supplied, BuiltInAtomicType.UntypedAtomic) == Affinity.Disjoint &&
                th.Relationship(supplied, BuiltInAtomicType.QName) == Affinity.Disjoint)
            {
                throw new XPathException("The name of a constructed element must be a string, QName, or untypedAtomic")
                    .WithErrorCode("XPTY0004").AsTypeError().WithLocation(Location);
            }
        }
        else if (!th.IsSubType(NameExp.ItemType, BuiltInAtomicType.String))
        {
            NameExp = SystemFunction.MakeCall("string", RetainedStaticContext, NameExp);
        }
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
                        var prefix = parts[0];
                        var uri = NamespaceResolver.GetUriForPrefix(prefix, true) ??
                                  throw new XPathException("Prefix " + prefix + " has not been declared")
                                      .WithErrorCode("XPST0081").AsStaticError();
                        NamespaceExp = new StringLiteral(uri.ToString());
                    }
                }
            }
            catch (XPathException e)
            {
                throw e.MaybeWithErrorCode(IsXslt ? "XTDE0820" : "XQDY0074")
                    .ReplacingErrorCode("FORG0001", IsXslt ? "XTDE0820" : "XQDY0074")
                    .ReplacingErrorCode("XPST0081", IsXslt ? "XTDE0830" : "XQDY0074")
                    .MaybeWithLocation(Location)
                    .AsStaticError();
            }
        }
        return base.TypeCheck(visitor, contextInfo);
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var ce = new ComputedElement(NameExp.Copy(rebindings), NamespaceExp?.Copy(rebindings), SchemaType,
                                     ValidationAction, IsBequeathNamespacesToChildren, IsAllowNameAsQName);
        ce.IsPreservingTypes = IsPreservingTypes;
        ExpressionTool.CopyLocationInfo(this, ce);
        ce.ContentExpression = ContentExpression.Copy(rebindings);
        return ce;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => _itemType ?? base.ItemType;

    /// <inheritdoc/>
    public override void OutputNamespaceNodes(IOutputter output, INodeName nodeName)
    {
        // no action
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ComputedElementElaborator();

    private QNameValue ComputeElementName(AtomicValue? nameValue, StringEvaluator? namespaceEvaluator, IXPathContext context)
    {
        var isXslt = IsXslt;
        var loc = Location;
        string prefix;
        string localName;
        NamespaceUri? uri = null;
        if (nameValue is null)
        {
            var err1 = new XPathException("Invalid element name (empty sequence)", isXslt ? "XTDE0820" : "XPTY0004", loc);
            throw DynamicError(loc, err1, context);
        }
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
                    throw new XPathException("Invalid EQName in computed element constructor: " + e.Message, "XQDY0074");
                }
                if (!NameChecker.IsValidNCName(localName))
                {
                    throw new XPathException("Local part of EQName in computed element constructor is invalid", "XQDY0074");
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
                catch (QNameException err)
                {
                    var message = "Invalid element name. " + err.Message;
                    if (rawName.Length == 0)
                    {
                        message = "Supplied element name is a zero-length string";
                    }
                    var err1 = new XPathException(message, isXslt ? "XTDE0820" : "XQDY0074", loc);
                    throw DynamicError(loc, err1, context);
                }
            }
        }
        else if (nameValue is QNameValue qnv && IsAllowNameAsQName)
        {
            localName = qnv.LocalName;
            uri = qnv.NamespaceUri;
            prefix = qnv.Prefix;
            if (prefix == "xmlns")
            {
                var err = new XPathException("Computed element name has prefix xmlns", "XQDY0096", loc);
                throw DynamicError(loc, err, context);
            }
        }
        else
        {
            var err = new XPathException("Computed element name has incorrect type", isXslt ? "XTDE0820" : "XPTY0004", loc);
            err.IsTypeError = true;
            throw DynamicError(loc, err, context);
        }
        if (namespaceEvaluator is null && uri is null)
        {
            uri = RetainedStaticContext.GetUriForPrefix(prefix, true);
            if (uri is null)
            {
                var errorCode = isXslt ? "XTDE0830" : prefix == "xmlns" ? "XQDY0096" : "XQDY0074";
                var err = new XPathException("Undeclared prefix in element name: " + prefix, errorCode, loc);
                throw DynamicError(loc, err, context);
            }
        }
        else
        {
            if (uri is null)
            {
                var nsUri = namespaceEvaluator!(context);
                uri = NamespaceUri.Of(nsUri);
                if (!StandardUriChecker.Instance.IsValidUri(uri.ToString()))
                {
                    var de = new XPathException("The value of the namespace attribute must be a valid URI", "XTDE0835", loc);
                    throw DynamicError(loc, de, context);
                }
            }
            if (uri.IsEmpty)
            {
                prefix = "";
            }
            if (prefix == "xmlns")
            {
                prefix = "x-xmlns";
            }
        }
        if (uri.Equals(NamespaceUri.Xmlns))
        {
            var err = new XPathException("Cannot create element in namespace " + uri, isXslt ? "XTDE0835" : "XQDY0096", loc);
            throw DynamicError(loc, err, context);
        }
        if (uri.Equals(NamespaceUri.Xml) != (prefix == "xml"))
        {
            var message = prefix == "xml"
                ? "When the prefix is 'xml', the namespace URI must be " + NamespaceConstant.Xml
                : "When the namespace URI is " + NamespaceConstant.Xml + ", the prefix must be 'xml'";
            var err = new XPathException(message, isXslt ? "XTDE0835" : "XQDY0096", loc);
            throw DynamicError(loc, err, context);
        }
        return new QNameValue(prefix, uri, localName);
    }

    private sealed class ComputedElementElaborator : ComplexNodePushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ComputedElement)Expression;
            var contentPusher = expr.ContentExpression.MakeElaborator().ElaborateForPush();
            var namespaceEvaluator = expr.NamespaceExp?.MakeElaborator().ElaborateForString(true);
            var localNameEvaluator = expr.NameExp.MakeElaborator().ElaborateForItem();
            ISchemaType typeCode = expr.ValidationAction == Validation.Preserve ? AnyType.Instance : Untyped.Instance;
            var loc = expr.Location;
            return (output, context) =>
            {
                try
                {
                    var elemName = expr.ComputeElementName((AtomicValue?)localNameEvaluator(context), namespaceEvaluator, context);
                    expr.CheckNotValidating();
                    output.SystemId ??= expr.StaticBaseUriString;
                    output.StartElement(new FingerprintedQName(elemName.StructuredQName),
                                        typeCode, loc, expr.StartElementProperties);
                    Expression.DispatchTailCall(contentPusher(output, context));
                    output.EndElement();
                }
                catch (XPathException e)
                {
                    throw e.MaybeWithLocation(loc).MaybeWithContext(context);
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("compElem", this);
        var flags = InheritanceFlags;
        if (IsLocal)
        {
            flags += "l";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        ExportValidationAndType(output);
        output.SetChildRole("name");
        NameExp.Export(output);
        if (NamespaceExp is not null)
        {
            output.SetChildRole("namespace");
            NamespaceExp.Export(output);
        }
        output.SetChildRole("content");
        ContentExpression.Export(output);
        output.EndElement();
    }
}
