// Ported from net/sf/saxon/expr/instruct/ResultDocument.java (Saxon-HE 13.1).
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
using Saxon.Serialize;
using Saxon.Style;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr.Instruct;

/// <summary>
/// XSLT's <c>xsl:result-document</c>: writes a secondary result, or the principal result when
/// its <c>href</c> is empty or the base output URI.
/// </summary>
/// <remarks>
/// Saxon-HE validates nothing: its schema is the Java's <c>MinimalSchema</c>, whose validator
/// passes events straight through, so no validation filter is added to the serializer.
/// Asynchronous output (<c>saxon:asynchronous</c>) is Saxon-EE's.
/// </remarks>
public class ResultDocument : Instruction, IContextOriginator
{
    private readonly Operand? _hrefOp;
    private readonly Operand? _formatOp;
    private Operand? _contentOp;
    private readonly Dictionary<StructuredQName, Operand> _serializationAttributes;
    private readonly int _validationAction;

    /// <summary>Creates the instruction.</summary>
    /// <param name="globalProperties">The properties of the static xsl:output (or the named format).</param>
    /// <param name="localProperties">The properties fixed on the xsl:result-document element.</param>
    /// <param name="href">The href AVT, or null.</param>
    /// <param name="formatExpression">The format AVT, if not known statically, or null.</param>
    /// <param name="validationAction">The validation mode.</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    /// <param name="serializationAttributes">The serialization attributes computed at run time.</param>
    /// <param name="characterMapIndex">The package's character maps, or null.</param>
    public ResultDocument(OutputProperties globalProperties, OutputProperties localProperties, Expression? href,
        Expression? formatExpression, int validationAction, ISchemaType? schemaType,
        IDictionary<StructuredQName, Expression> serializationAttributes, CharacterMapIndex? characterMapIndex)
    {
        GlobalProperties = globalProperties ?? throw new ArgumentNullException(nameof(globalProperties));
        LocalProperties = localProperties ?? throw new ArgumentNullException(nameof(localProperties));
        if (serializationAttributes is null)
        {
            throw new ArgumentNullException(nameof(serializationAttributes));
        }
        if (href is not null)
        {
            _hrefOp = new Operand(this, href, OperandRole.SingleAtomic);
        }
        if (formatExpression is not null)
        {
            _formatOp = new Operand(this, formatExpression, OperandRole.SingleAtomic);
        }
        _validationAction = schemaType is null ? validationAction : Validation.ByType;
        SchemaType = schemaType;
        _serializationAttributes = new Dictionary<StructuredQName, Operand>(serializationAttributes.Count);
        foreach (var entry in serializationAttributes)
        {
            _serializationAttributes[entry.Key] = new Operand(this, entry.Value, OperandRole.SingleAtomic);
        }
        CharacterMapIndex = characterMapIndex;
        foreach (var e in serializationAttributes.Values)
        {
            AdoptChildExpression(e);
        }
    }

    /// <summary>The properties of the static xsl:output declaration.</summary>
    public OutputProperties GlobalProperties { get; }

    /// <summary>The serialization properties fixed on the element.</summary>
    public OutputProperties LocalProperties { get; }

    /// <summary>The package's character maps, or null.</summary>
    public CharacterMapIndex? CharacterMapIndex { get; }

    /// <summary>The schema type to validate against, or null.</summary>
    public ISchemaType? SchemaType { get; }

    /// <summary>The validation mode.</summary>
    public int ValidationAction => _validationAction;

    /// <summary>
    /// Whether a relative href is resolved against the static base URI instead of the base
    /// output URI (used for <c>fn:put()</c>).
    /// </summary>
    public bool IsResolveAgainstStaticBase { get; set; }

    /// <summary>Whether the output may be written asynchronously (Saxon-EE only).</summary>
    public bool IsAsynchronous { get; set; }

    /// <summary>The href expression, or null.</summary>
    public Expression? Href => _hrefOp?.ChildExpression;

    /// <summary>The format expression, or null if the format was known statically.</summary>
    public Expression? FormatExpression => _formatOp?.ChildExpression;

    /// <summary>The content expression.</summary>
    public Expression ContentExpression
    {
        get => _contentOp!.ChildExpression;
        set => _contentOp = new Operand(this, value, OperandRole.SingleAtomic);
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        TypeCheckChildren(visitor, contextInfo);
        var method = GetStaticSerializationProperty(Style.XSLResultDocument.Method);
        var contentDependentMethod = method is null && _formatOp is null &&
                                     !_serializationAttributes.ContainsKey(Style.XSLResultDocument.Method);
        var buildTree = GetStaticSerializationProperty(Style.XSLResultDocument.BuildTree) == "yes";
        if (buildTree || contentDependentMethod || method is "xml" or "html" or "xhtml" or "text")
        {
            try
            {
                DocumentInstr.CheckContentSequence(_contentOp!, _validationAction, SchemaType);
            }
            catch (XPathException err)
            {
                throw err.MaybeWithLocation(Location);
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.HasSideEffects;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        OptimizeChildren(visitor, contextInfo);
        if (IsAsynchronous)
        {
            var e = ParentExpression;
            while (e is not null)
            {
                if (e is LetExpression let && ExpressionTool.DependsOnVariable(ContentExpression, [let]))
                {
                    let.NeedsEagerEvaluation = true;
                }
                e = e.ParentExpression;
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var map = new Dictionary<StructuredQName, Expression>();
        foreach (var entry in _serializationAttributes)
        {
            map[entry.Key] = entry.Value.ChildExpression.Copy(rebindings);
        }
        var r = new ResultDocument(GlobalProperties, LocalProperties, Href?.Copy(rebindings),
            FormatExpression?.Copy(rebindings), _validationAction, SchemaType, map, CharacterMapIndex);
        ExpressionTool.CopyLocationInfo(this, r);
        r.ContentExpression = ContentExpression.Copy(rebindings);
        r.IsResolveAgainstStaticBase = IsResolveAgainstStaticBase;
        r.IsAsynchronous = IsAsynchronous;
        return r;
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslResultDocument;

    /// <inheritdoc/>
    public override IItemType ItemType => ErrorType.Instance;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var list = new List<Operand>(6) { _contentOp! };
        if (_hrefOp is not null)
        {
            list.Add(_hrefOp);
        }
        if (_formatOp is not null)
        {
            list.Add(_formatOp);
        }
        list.AddRange(_serializationAttributes.Values);
        return list;
    }

    /// <summary>
    /// Writes the result document: opens the destination, sends it the content, and closes it.
    /// Called by <see cref="Configuration.ProcessResultDocument"/>.
    /// </summary>
    /// <param name="content">Evaluates the content.</param>
    /// <param name="context">The dynamic context.</param>
    public void ProcessInstruction(PushEvaluator content, IXPathContext context)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var savedOutputUri = context.CurrentOutputUri;
        var output = ProcessLeft(context);
        var failed = false;
        try
        {
            Expression.DispatchTailCall(content(output, context));
        }
        catch (XPathException err)
        {
            failed = true;
            throw err.MaybeWithLocation(Location).MaybeWithContext(context);
        }
        finally
        {
            try
            {
                output.Close();
            }
            catch (XPathException) when (failed)
            {
                // the original error is the one to report
            }
        }
        context.CurrentOutputUri = savedOutputUri;
    }

    /// <summary>With timing on, logs where a secondary result is written.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="result">The receiver for the result.</param>
    public static void TraceDestination(IXPathContext context, IReceiver result)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (result is null)
        {
            throw new ArgumentNullException(nameof(result));
        }
        var config = context.Configuration;
        if (config.IsTiming)
        {
            // The Java names a StreamResult, SAXResult or DOMResult without a system ID; a
            // receiver is none of those, so it's named by its class.
            var dest = result.SystemId ?? result.GetType().FullName;
            config.Logger.LogInfo("Writing to " + dest);
        }
    }

    /// <summary>Opens the destination of the result document.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>An opened outputter writing to the destination.</returns>
    /// <exception cref="XPathException">The destination can't be used.</exception>
    public ComplexContentOutputter ProcessLeft(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var controller = (XsltController)context.Controller!;
        CheckNotTemporaryOutputState(context);
        var computedLocalProps = GatherOutputProperties(context);
        if (computedLocalProps.GetProperty(SaxonOutputKeys.ParameterDocument) is { } paramDoc && StaticBaseUriString is { } sbu)
        {
            try
            {
                computedLocalProps.SetProperty(SaxonOutputKeys.ParameterDocument, ResolveUri.MakeAbsolute(paramDoc, sbu).ToAsciiString());
            }
            catch (FormatException e)
            {
                throw new XPathException(e.Message, e);
            }
        }
        var serParams = new SerializationProperties(computedLocalProps, CharacterMapIndex);
        IReceiver? output = null;
        var hrefValue = "";
        if (Href is { } href)
        {
            hrefValue = IriToUri.DoIriToUri(href.EvaluateAsString(context)).ToString();
        }
        if (hrefValue.Length == 0 || hrefValue == controller.BaseOutputUri)
        {
            if (controller.Gatekeeper is { } gateKeeper)
            {
                gateKeeper.UseAsSecondary();
                output = gateKeeper.MakeReceiver(serParams);
            }
        }
        if (output is null)
        {
            try
            {
                var resolver = controller.ResultDocumentResolver ?? StandardResultDocumentResolver.Instance;
                output = MakeReceiver(hrefValue, StaticBaseUriString, context, resolver, serParams, IsResolveAgainstStaticBase);
                TraceDestination(context, output);
            }
            catch (XPathException e)
            {
                throw e.MaybeWithLocation(Location).MaybeWithContext(context);
            }
        }
        var systemId = output.SystemId;
        var nr = new NamespaceReducer(output);
        var cco = new ComplexContentOutputter(nr) { SystemId = systemId };
        context.CurrentOutputUri = systemId;
        cco.Open();
        return cco;
    }

    private void CheckNotTemporaryOutputState(IXPathContext context)
    {
        if (context.TemporaryOutputState != 0)
        {
            throw new XPathException("Cannot execute xsl:result-document while evaluating xsl:" +
                                     context.Configuration.NamePool.GetLocalName(context.TemporaryOutputState))
                .WithErrorCode("XTDE1480")
                .WithLocation(Location);
        }
    }

    /// <summary>
    /// Asks a resolver for the destination of a result document, and checks that its URI
    /// hasn't been read or written already.
    /// </summary>
    /// <param name="hrefValue">The href, converted to a URI; empty for the base output URI.</param>
    /// <param name="baseUri">The static base URI.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="resolveAgainstStaticBase">Whether to resolve the href against
    /// <paramref name="baseUri"/> rather than the base output URI.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="XPathException">The resolver failed, or the URI has been used (XTDE1490, XTDE1500).</exception>
    public static IReceiver MakeReceiver(string hrefValue, string? baseUri, IXPathContext context,
        IResultDocumentResolver resolver, SerializationProperties parameters, bool resolveAgainstStaticBase)
    {
        if (hrefValue is null)
        {
            throw new ArgumentNullException(nameof(hrefValue));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (resolver is null)
        {
            throw new ArgumentNullException(nameof(resolver));
        }
        var controller = context.Controller!;
        var @base = resolveAgainstStaticBase ? baseUri : controller.BaseOutputUri;
        try
        {
            var output = resolver.Resolve(context, hrefValue, @base, parameters);
            var systemId = output.SystemId;
            if (systemId is null)
            {
                systemId = ResolveUri.MakeAbsolute(hrefValue, @base).ToAsciiString();
                output.SystemId = systemId;
            }
            CheckAcceptableUri(context, systemId);
            return output;
        }
        catch (XPathException)
        {
            throw;
        }
        catch (Exception err) when (err is not OutOfMemoryException)
        {
            throw new XPathException("Exception thrown by output resolver", err);
        }
    }

    /// <summary>
    /// Checks that a URI hasn't been read (XTDE1500) or written (XTDE1490) already, and records
    /// that it has now been written.
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="uri">The URI, or null.</param>
    public static void CheckAcceptableUri(IXPathContext context, string? uri)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var controller = (XsltController)context.Controller!;
        if (uri is not null)
        {
            if (controller.DocumentPool.Find(uri) is not null)
            {
                throw new XPathException("Cannot write to a URI that has already been read: " +
                                         (uri == Controller.AnonymousPrincipalOutputUri ? "(implicit output URI)" : uri))
                    .WithXPathContext(context)
                    .WithErrorCode("XTDE1500");
            }
            var documentKey = new DocumentKey(uri);
            lock (controller)
            {
                if (!controller.CheckUniqueOutputDestination(documentKey))
                {
                    throw new XPathException("Cannot write more than one result document to the same URI: " +
                                             (uri == Controller.AnonymousPrincipalOutputUri ? "(implicit output URI)" : uri))
                        .WithXPathContext(context)
                        .WithErrorCode("XTDE1490");
                }
                controller.AddUnavailableOutputDestination(documentKey);
            }
        }
    }

    /// <summary>
    /// The serialization properties of this result document: the named or default output
    /// format, overridden by the properties on the element.
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The format doesn't exist (XTDE1460), or a property's value isn't valid (XTDE0030).</exception>
    public OutputProperties GatherOutputProperties(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var controller = context.Controller!;
        var config = context.Configuration;
        var computedGlobalProps = GlobalProperties;
        var nsResolver = RetainedStaticContext!;
        var allow40 = PackageData.HostLanguageVersion >= 40;
        if (FormatExpression is { } formatExpr)
        {
            StructuredQName qName;
            var format = formatExpr.EvaluateAsString(context).ToString();
            if (format.StartsWith("Q{", StringComparison.Ordinal))
            {
                qName = allow40 ? StructuredQName.FromEQName40(format) : StructuredQName.FromEQName(format);
            }
            else
            {
                string[] parts;
                try
                {
                    parts = NameChecker.GetQNameParts(format);
                }
                catch (QNameException)
                {
                    throw new XPathException("The requested output format " + Err.Wrap(format) + " is not a valid QName")
                        .WithErrorCode("XTDE1460")
                        .WithXPathContext(context)
                        .WithLocation(formatExpr.Location);
                }
                var uri = nsResolver.GetUriForPrefix(parts[0], false)
                    ?? throw new XPathException("The namespace prefix in the format name " + format + " is undeclared")
                        .WithLocation(formatExpr.Location)
                        .WithErrorCode("XTDE1460")
                        .WithXPathContext(context);
                qName = new StructuredQName(parts[0], uri, parts[1]);
            }
            computedGlobalProps = ((StylesheetPackage)RetainedStaticContext!.PackageData).GetNamedOutputProperties(qName)
                ?? throw new XPathException("There is no xsl:output format named " + format)
                    .WithErrorCode("XTDE1460")
                    .WithXPathContext(context);
        }
        var computedLocalProps = new OutputProperties(computedGlobalProps);
        foreach (var key in LocalProperties.PropertyNames)
        {
            var qName = StructuredQName.FromClarkName(key);
            try
            {
                SetSerializationProperty(computedLocalProps, qName.NamespaceUri, qName.LocalPart,
                    LocalProperties.GetProperty(key)!, nsResolver, true, config);
            }
            catch (XPathException e)
            {
                throw e.WithErrorCode("XTDE0030").MaybeWithLocation(Location);
            }
        }
        foreach (var entry in _serializationAttributes)
        {
            var value = entry.Value.ChildExpression.EvaluateAsString(context).ToString();
            var lname = entry.Key.LocalPart;
            var uri = entry.Key.NamespaceUri;
            try
            {
                SetSerializationProperty(computedLocalProps, uri, lname, value, nsResolver, false, config);
            }
            catch (XPathException e)
            {
                e.SetErrorCode("XTDE0030");
                e.MaybeSetLocation(Location);
                e.MaybeSetContext(context);
                // As in the Java, the error code has just been set, so this is never a warning.
                if (e.ErrorCodeQName is { } code && code.HasUri(NamespaceUri.Saxon) &&
                    code.LocalPart.StartsWith("SXWN", StringComparison.Ordinal))
                {
                    controller.ErrorReporter.Report(new XmlProcessingException(e) { IsWarning = true });
                }
                else
                {
                    throw;
                }
            }
        }
        computedLocalProps.SetProperty(SaxonOutputKeys.SpecVersion, "3.1");
        return computedLocalProps;
    }

    /// <summary>
    /// The value of a serialization property known statically, or null if it's computed at
    /// run time or not set.
    /// </summary>
    /// <param name="name">The property's name.</param>
    public string? GetStaticSerializationProperty(StructuredQName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        var clarkName = name.ClarkName;
        if (LocalProperties.GetProperty(clarkName) is { } local)
        {
            return local;
        }
        if (_serializationAttributes.ContainsKey(name))
        {
            return null; // value is computed dynamically
        }
        return GlobalProperties.GetProperty(clarkName);
    }

    /// <summary>
    /// Validates and sets a serialization parameter given as a string (an attribute of
    /// xsl:output, or the value attribute of an element in output:serialization-parameters).
    /// </summary>
    /// <param name="details">The parameters to set it in.</param>
    /// <param name="uri">The parameter's namespace (empty for a standard one).</param>
    /// <param name="lname">The parameter's local name.</param>
    /// <param name="value">The value.</param>
    /// <param name="nsResolver">Resolves prefixes in the value, or null.</param>
    /// <param name="prevalidated">Whether the value is known to be valid.</param>
    /// <param name="config">The configuration.</param>
    /// <exception cref="XPathException">The value isn't valid (SEPM0016), or the parameter isn't known (XQST0109).</exception>
    public static void SetSerializationProperty(OutputProperties details, NamespaceUri uri, string lname,
        string value, INamespaceResolver? nsResolver, bool prevalidated, Configuration config)
    {
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (lname is null)
        {
            throw new ArgumentNullException(nameof(lname));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var sf = config.SerializerFactory;
        var clarkName = lname;
        if (!uri.IsEmpty)
        {
            clarkName = "{" + uri + "}" + lname;
        }
        if (!uri.IsEmpty && !NamespaceUri.Saxon.Equals(uri))
        {
            details.SetProperty('{' + uri.ToString() + '}' + lname, value);
            return;
        }
        switch (clarkName)
        {
            case "method":
                value = Whitespace.Trim(value);
                if (value.StartsWith("Q{}", StringComparison.Ordinal) && value.Length > 3)
                {
                    value = value.Substring(3);
                }
                if (value is "xml" or "html" or "text" or "xhtml" or "json" or "adaptive"
                    || prevalidated || value.StartsWith("{", StringComparison.Ordinal))
                {
                    details.SetProperty(OutputKeys.Method, value);
                }
                else if (value.StartsWith("Q{", StringComparison.Ordinal))
                {
                    details.SetProperty(OutputKeys.Method, value.Substring(1));
                }
                else
                {
                    string[] parts;
                    try
                    {
                        parts = NameChecker.GetQNameParts(value);
                    }
                    catch (QNameException e)
                    {
                        throw new XPathException("Invalid method name. " + e.Message).WithErrorCode("SEPM0016").AsStaticError();
                    }
                    var prefix = parts[0];
                    if (prefix.Length == 0)
                    {
                        throw new XPathException("method must be xml, html, xhtml, text, json, adaptive, or a prefixed name")
                            .WithErrorCode("SEPM0016").AsStaticError();
                    }
                    if (nsResolver is not null)
                    {
                        var muri = nsResolver.GetUriForPrefix(prefix, false)
                            ?? throw new XPathException("Namespace prefix '" + prefix + "' has not been declared")
                                .WithErrorCode("SEPM0016").AsStaticError();
                        details.SetProperty(OutputKeys.Method, '{' + muri.ToString() + '}' + parts[1]);
                    }
                    else
                    {
                        details.SetProperty(OutputKeys.Method, value);
                    }
                }
                break;
            case "use-character-maps":
                // the use-character-maps attribute is always prevalidated
                details.SetProperty(SaxonOutputKeys.UseCharacterMaps,
                    (details.GetProperty(SaxonOutputKeys.UseCharacterMaps) ?? "") + value);
                break;
            case "cdata-section-elements":
            case "suppress-indentation":
            case SaxonOutputKeys.DoubleSpace:
                ProcessListOfNodeNames(details, clarkName, value, nsResolver, true, prevalidated, false);
                break;
            case SaxonOutputKeys.AttributeOrder:
                ProcessListOfNodeNames(details, clarkName, value, nsResolver, false, prevalidated, true);
                break;
            case SaxonOutputKeys.NextInChain:
                break;
            default:
                if (clarkName == "output-version")
                {
                    clarkName = "version";
                }
                if (!prevalidated)
                {
                    try
                    {
                        if (!SaxonOutputKeys.IsUnstrippedProperty(clarkName))
                        {
                            value = Whitespace.Trim(value);
                        }
                        value = sf.CheckOutputProperty(clarkName, value)!;
                    }
                    catch (XPathException err)
                    {
                        err.MaybeSetErrorCode("SEPM0016");
                        throw;
                    }
                }
                details.SetProperty(clarkName, value);
                break;
        }
    }

    private static void ProcessListOfNodeNames(OutputProperties details, string key, string value,
        INamespaceResolver? nsResolver, bool useDefaultNS, bool prevalidated, bool allowStar)
    {
        var existing = details.GetProperty(key) ?? "";
        var s = SaxonOutputKeys.ParseListOfNodeNames(value, nsResolver, useDefaultNS, prevalidated, allowStar, "SEPM0016");
        details.SetProperty(key, existing + s);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ResultDocumentElaborator();

    private sealed class ResultDocumentElaborator : PushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ResultDocument)Expression;
            var contentPush = expr.ContentExpression.MakeElaborator().ElaborateForPush();
            return (_, context) =>
            {
                expr.CheckNotTemporaryOutputState(context);
                context.Configuration.ProcessResultDocument(expr, contentPush, context);
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("resultDoc", this);
        output.EmitAttribute("global", ExportProperties(GlobalProperties));
        output.EmitAttribute("local", ExportProperties(LocalProperties));
        if (_validationAction != Validation.Skip && _validationAction != Validation.ByType)
        {
            output.EmitAttribute("validation", Validation.Describe(_validationAction));
        }
        if (SchemaType is { } schemaType)
        {
            output.EmitAttribute("type", schemaType.StructuredQName);
        }
        if (IsAsynchronous)
        {
            output.EmitAttribute("flags", "a");
        }
        if (Href is not null)
        {
            output.SetChildRole("href");
            Href.Export(output);
        }
        if (FormatExpression is not null)
        {
            output.SetChildRole("format");
            FormatExpression.Export(output);
        }
        foreach (var p in _serializationAttributes)
        {
            output.SetChildRole(p.Key.EQName);
            p.Value.ChildExpression.Export(output);
        }
        output.SetChildRole("content");
        ContentExpression.Export(output);
        output.EndElement();
    }

    // The properties as "name=value" lines, in the Java's hash order.
    private static string ExportProperties(OutputProperties props)
    {
        var writer = new System.Text.StringBuilder();
        var entries = new List<KeyValuePair<string, string>>();
        foreach (var k in props.PropertyNames)
        {
            entries.Add(new KeyValuePair<string, string>(k, props.GetProperty(k)!));
        }
        foreach (var entry in Trace.AbstractTraceListener.JavaHashMapOrder(entries))
        {
            var key = entry.Key;
            var val = entry.Value;
            if (key == SaxonOutputKeys.ItemSeparator || key == SaxonOutputKeys.Newline)
            {
                val = ExpressionPresenter.JsEscape(val);
            }
            if (key == SaxonOutputKeys.UseCharacterMaps || key == OutputKeys.Method)
            {
                val = val.Replace("{", "Q{");
            }
            var adjustedKey = key.StartsWith("{", StringComparison.Ordinal) ? "Q" + key : key;
            writer.Append(adjustedKey).Append('=').Append(val).Append('\n');
        }
        return writer.ToString();
    }
}
