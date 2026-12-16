// Ported from net/sf/saxon/style/XSLResultDocument.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:result-document</c> element in the stylesheet.</summary>
/// <remarks>
/// The Java's list of formatting attribute names (<c>fans</c>) is
/// <see cref="XSLOutput.FormattingAttributeNames"/>.
/// </remarks>
internal class XSLResultDocument : StyleElement
{
    /// <summary>The name of the <c>method</c> serialization property.</summary>
    public static readonly StructuredQName Method = new("", NamespaceUri.Null, "method");

    /// <summary>The name of the <c>build-tree</c> serialization property.</summary>
    public static readonly StructuredQName BuildTree = new("", NamespaceUri.Null, "build-tree");

    private Expression? _href;
    private StructuredQName? _formatQName;
    private Expression? _formatExpression;
    private int _validationAction = Validation.Strip;
    private ISchemaType? _schemaType;
    private readonly Dictionary<StructuredQName, Expression> _serializationAttributes = new(10);
    private bool _async = true;
    private Expression? _select;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? formatAttribute = null;
        string? validationAtt = null;
        string? typeAtt = null;
        string? useCharacterMapsAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var name = attName.StructuredQName;
            var value = att.Value;
            var f = name.ClarkName;
            if (f == "format")
            {
                formatAttribute = Whitespace.Trim(value);
                _formatExpression = MakeAttributeValueTemplate(formatAttribute, att);
            }
            else if (f == "href")
            {
                _href = MakeAttributeValueTemplate(Whitespace.Trim(value), att);
            }
            else if (f == "validation")
            {
                validationAtt = Whitespace.Trim(value);
            }
            else if (f == "type")
            {
                typeAtt = Whitespace.Trim(value);
            }
            else if (f == "use-character-maps")
            {
                useCharacterMapsAtt = Whitespace.Trim(value);
            }
            else if (f == "select")
            {
                if (RequireXslt40Attribute("select"))
                {
                    _select = MakeExpression(value, att);
                }
            }
            else if (XSLOutput.FormattingAttributeNames.Contains(f) ||
                     (f.StartsWith("{", StringComparison.Ordinal) && f != StandardNames.SaxonAsychronous))
            {
                var val = value;
                if (f != SaxonOutputKeys.ItemSeparator && f != SaxonOutputKeys.Newline)
                {
                    val = Whitespace.Trim(value);
                }
                if (f == SaxonOutputKeys.EscapeSolidus)
                {
                    RequireXslt40Attribute(f);
                }
                if (f == "{http://saxon.sf.net/}canonical")
                {
                    name = new StructuredQName("", NamespaceUri.Null, "canonical");
                }
                _serializationAttributes[name] = MakeAttributeValueTemplate(val, att);
            }
            else if (name.LocalPart == "asynchronous" && name.HasUri(NamespaceUri.Saxon))
            {
                _async = ProcessBooleanAttribute("saxon:asynchronous", value);
                if (Compilation.CompilerInfo.IsCompileWithTracing)
                {
                    _async = false;
                }
                else if (Configuration.EditionCode != "EE")
                {
                    IssueWarning("saxon:asynchronous - ignored when not running Saxon-EE", SaxonErrorCode.SXWN9013);
                    _async = false;
                }
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (formatAttribute is not null)
        {
            if (_formatExpression is StringLiteral formatLiteral)
            {
                _formatQName = MakeQName(formatLiteral.Stringify(), "XTDE1460", "format");
                _formatExpression = null;
            }
            else
            {
                PrincipalStylesheetModule.SetNeedsDynamicOutputProperties(true);
            }
        }
        _validationAction = validationAtt is null ? GetDefaultValidation() : ValidateValidationAttribute(validationAtt);
        if (typeAtt is not null)
        {
            if (!IsSchemaAware)
            {
                CompileError("The @type attribute is available only with a schema-aware XSLT processor", "XTSE1660");
            }
            _schemaType = GetSchemaType(typeAtt);
            _validationAction = Validation.ByType;
        }
        if (typeAtt is not null && validationAtt is not null)
        {
            CompileError("The @validation and @type attributes are mutually exclusive", "XTSE1505");
        }
        if (useCharacterMapsAtt is not null)
        {
            var s = XSLOutput.PrepareCharacterMaps(this, useCharacterMapsAtt, new OutputProperties());
            _serializationAttributes[new StructuredQName("", NamespaceUri.Null, "use-character-maps")] = new StringLiteral(s);
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckSelectXorContent(true);
        if (_href is not null && !Configuration.AllowExternalFunctions)
        {
            CompileError("xsl:result-document is disabled when extension functions are disabled");
        }
        _href = TypeCheck("href", _href);
        _formatExpression = TypeCheck("format", _formatExpression);
        if (_select is not null)
        {
            _select = TypeCheck("select", _select);
        }
        foreach (var prop in new List<StructuredQName>(_serializationAttributes.Keys))
        {
            var exp1 = _serializationAttributes[prop];
            var exp2 = TypeCheck(prop.DisplayName, exp1)!;
            if (!ReferenceEquals(exp1, exp2))
            {
                _serializationAttributes[prop] = exp2;
            }
        }
        ContainingPackage!.CreatesSecondaryResultDocuments = true;
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        for (var node = Parent; node is not null; node = node.Parent)
        {
            // Saxon-HE has no updating functions.
            if (node is XSLGeneralVariable or XSLFunction)
            {
                IssueWarning("An xsl:result-document instruction inside " + node.DisplayName +
                             " will always fail at run-time", "XTDE1480");
                return new ErrorExpression("Call to xsl:result-document while in temporary output state", "XTDE1480", false);
            }
        }
        OutputProperties globalProps;
        if (_formatExpression is null)
        {
            try
            {
                globalProps = PrincipalStylesheetModule.GatherOutputProperties(_formatQName);
            }
            catch (XPathException)
            {
                CompileError("Named output format has not been defined", "XTDE1460");
                return null;
            }
        }
        else
        {
            globalProps = new OutputProperties();
            PrincipalStylesheetModule.SetNeedsDynamicOutputProperties(true);
        }
        if (_formatExpression is null && globalProps.GetProperty("method") is null &&
            !_serializationAttributes.ContainsKey(Method))
        {
            var kids = IterateChildAxis(null);
            if (kids.Next() is LiteralResultElement first)
            {
                string method;
                if (first.NamespaceUri.Equals(NamespaceUri.Xhtml) && first.LocalPart == "html")
                {
                    method = "xhtml";
                }
                else if (string.Equals(first.LocalPart, "html", StringComparison.OrdinalIgnoreCase) && first.NamespaceUri.IsEmpty)
                {
                    method = "html";
                }
                else
                {
                    method = "xml";
                }
                globalProps.SetProperty("method", method);
            }
        }
        var localProps = new OutputProperties();
        var fixedProperties = new HashSet<StructuredQName>();
        var namespaceResolver = StaticContext.NamespaceResolver;
        foreach (var entry in _serializationAttributes)
        {
            if (entry.Value is StringLiteral literal)
            {
                var property = entry.Key;
                try
                {
                    ResultDocument.SetSerializationProperty(localProps, property.NamespaceUri, property.LocalPart,
                        literal.Stringify(), namespaceResolver, false, compilation.Configuration);
                    fixedProperties.Add(property);
                }
                catch (XPathException e)
                {
                    if (e.ErrorCodeQName is { } code && code.HasUri(NamespaceUri.Saxon))
                    {
                        CompileWarning(e.Message, code);
                    }
                    else
                    {
                        CompileError(e.WithErrorCode("XTSE0020"));
                    }
                }
            }
        }
        foreach (var p in fixedProperties)
        {
            _serializationAttributes.Remove(p);
        }
        var inst = new ResultDocument(globalProps, localProps, _href, _formatExpression, _validationAction,
            _schemaType, _serializationAttributes, ContainingPackage!.CharacterMapIndex);
        var content = _select ?? CompileSequenceConstructor(compilation, decl, true) ?? Literal.MakeEmptySequence();
        inst.ContentExpression = content;
        inst.IsAsynchronous = _async;
        inst.SetLocation(AllocateLocation());
        return inst;
    }
}
