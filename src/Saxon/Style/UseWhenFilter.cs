// Ported from net/sf/saxon/style/UseWhenFilter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree;
using Sagain.Tree.Linked;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.Coercion;
using Sagain.Value;
using ResourceRequest = Sagain.Lib.ResourceRequest;

namespace Sagain.Style;

/// <summary>
/// A filter on the way from the parser to the stylesheet tree that does what is done while a
/// stylesheet module is read: it drops elements whose <c>use-when</c> is false, expands shadow
/// attributes, evaluates static variables and parameters, loads included and imported
/// modules (so their static variables are known), and records the names of modes.
/// </summary>
internal class UseWhenFilter : ProxyReceiver
{
    private int _depthOfHole;
    private bool _emptyStylesheetElement;
    private readonly Stack<NamespaceUri?> _defaultNamespaceStack = new();
    private readonly Stack<int> _versionStack = new();
    private readonly DateTimeValue _currentDateTime = DateTimeValue.Now();
    private readonly Compilation _compilation;
    private readonly Stack<string?> _systemIdStack = new();
    private readonly Stack<JavaUri?> _baseUriStack = new();
    private readonly NestedIntegerValue _precedence;
    private int _importCount;
    private readonly LinkedTreeBuilder _treeBuilder;

    /// <summary>Makes the filter.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="next">The tree builder that receives what passes the filter.</param>
    /// <param name="precedence">The import precedence of the module being read.</param>
    public UseWhenFilter(Compilation compilation, LinkedTreeBuilder next, NestedIntegerValue precedence)
        : base(next)
    {
        _compilation = compilation ?? throw new ArgumentNullException(nameof(compilation));
        _precedence = precedence ?? throw new ArgumentNullException(nameof(precedence));
        _treeBuilder = next;
    }

    /// <summary>The namespaces fixed by an XSLT 4.0 <c>fixed-namespaces</c> attribute, or null.</summary>
    public NamespaceMap? FixedNamespaces { get; private set; }

    /// <inheritdoc/>
    public override void Open()
    {
        NextReceiver.Open();
        var sysId = SystemId ?? "";
        _systemIdStack.Push(sysId);
        try
        {
            _baseUriStack.Push(new JavaUri(sysId));
        }
        catch (FormatException)
        {
            try
            {
                _baseUriStack.Push(new JavaUri(new Uri(Path.GetFullPath(sysId)).AbsoluteUri));
            }
            catch (Exception e) when (e is FormatException or ArgumentException or NotSupportedException or PathTooLongException)
            {
                // If we can't get the base URI, the base URI stack is left as it is
            }
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        var fp = elemName.ObtainFingerprint(NamePool);
        var inXsltNamespace = elemName.HasUri(NamespaceUri.Xslt);
        var stdAttUri = inXsltNamespace && fp != StandardNames.XslRecord ? NamespaceUri.Null : NamespaceUri.Xslt;
        DocumentImpl? includedDoc = null;

        var pa = StartElementProcessAttributes(elemName, attributes, namespaces, inXsltNamespace, stdAttUri);
        _defaultNamespaceStack.Push(pa.XPathDefaultNamespaceAtt);
        if (_emptyStylesheetElement)
        {
            _depthOfHole++;
            return;
        }
        if (_depthOfHole == 0)
        {
            var baseUri = ProcessBaseUri(location, pa.XmlBaseAtt);
            var ignore = false;
            var version = GetVersion(pa, fp);
            _versionStack.Push(version);
            if (inXsltNamespace && _defaultNamespaceStack.Count == 2
                && version > 30 && !ElementAvailable.IsXslt30Element(fp))
            {
                // top level element in XSLT namespace, not known in XSLT 3.0, forwards-compatible mode
                ignore = true;
            }
            if (pa.HasShadowAttributes && !ignore)
            {
                attributes = ProcessShadowAttributes(elemName, attributes, namespaces, location, baseUri);
                var uw = attributes.GetValue(stdAttUri, "use-when");
                if (uw is not null)
                {
                    pa.UseWhenAtt = uw;
                }
            }
            if (!ignore && CheckUseEvaluateWhen(pa, fp, location, baseUri, namespaces, elemName, stdAttUri))
            {
                return;
            }
            if (inXsltNamespace)
            {
                includedDoc = HandleXsltElement(elemName, baseUri, fp, pa, attributes, namespaces, location);
            }
            NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
            CheckTargetDocument(includedDoc);
        }
        else
        {
            _depthOfHole++;
        }
    }

    private void CheckTargetDocument(DocumentImpl? includedDoc)
    {
        if (includedDoc is not null)
        {
            var node = (XSLGeneralIncorporate)_treeBuilder.CurrentParentNode!;
            node.TargetDocument = includedDoc;
        }
    }

    private bool CheckUseEvaluateWhen(ParsedAttributes pa, int fp, ILocation location, JavaUri? baseUri, NamespaceMap namespaces,
                                      INodeName elemName, NamespaceUri stdAttUri)
    {
        if (pa.UseWhenAtt is not null)
        {
            var attLoc = new AttributeLocation(elemName.StructuredQName, new StructuredQName("", stdAttUri, "use-when"), location);
            if (!EvaluateUseWhen(pa.UseWhenAtt, attLoc, baseUri?.ToString(), namespaces))
            {
                if (fp is StandardNames.XslStylesheet or StandardNames.XslTransform or StandardNames.XslPackage)
                {
                    _emptyStylesheetElement = true;
                }
                else
                {
                    _depthOfHole = 1;
                    return true;
                }
            }
        }
        return false;
    }

    private int GetVersion(ParsedAttributes pa, int fp)
    {
        var version = int.MinValue;
        if (pa.VersionAtt is not null && fp != StandardNames.XslOutput)
        {
            version = ProcessVersionAttribute(pa.VersionAtt);
        }
        if (version == int.MinValue)
        {
            version = _versionStack.Count == 0 ? 30 : _versionStack.Peek();
        }
        return version;
    }

    private DocumentImpl? ProcessIncludeImport(INodeName elemName, ILocation location, JavaUri? baseUri,
                                               string? href, bool isImport, bool is40)
    {
        if (href is null)
        {
            throw new XPathException("Missing href attribute on " + elemName.DisplayName, "XTSE0010");
        }

        // TODO: handle fragment identifiers (the Java has the same note)

        var newPrecedence = _precedence;
        if (isImport)
        {
            newPrecedence = _precedence.Stem!.Append(_precedence.Leaf - 1).Append(2 * ++_importCount);
        }

        var config = Configuration;
        var resolver = _compilation.CompilerInfo.ResourceResolver;
        var baseUriStr = baseUri?.ToString();
        var key = DocumentFn.ComputeStylesheetDocumentKey(href, baseUriStr, _compilation.PackageData);
        var map = _compilation.StylesheetModules;
        if (map.TryGetValue(key, out var loaded))
        {
            // We've already processed this stylesheet module; don't do it again.
            if (is40 && _compilation.ExistsLoadedModule(key, newPrecedence))
            {
                return null;
            }
            _compilation.AddLoadedModule(key, newPrecedence);
            return loaded;
        }
        _compilation.AddLoadedModule(key, newPrecedence);
        var request = new ResourceRequest
        {
            RelativeUri = href,
            BaseUri = baseUriStr,
            Uri = key.AbsoluteUri,
            Nature = ResourceRequest.XsltNature,
            Purpose = ResourceRequest.AnyPurpose,
        };
        var source = request.Resolve(resolver, config.ResourceResolver, new DirectResourceResolver(config))
                     ?? throw new XPathException("Unable to resolve " + elemName.DisplayName + " stylesheet URI " + href, "XTSE0165")
                         .WithLocation(location);
        if (source is EmptySource)
        {
            source = new StreamSource(
                new StringReader("<xsl:transform version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'/>"), null);
        }
        try
        {
            var includedDoc = StylesheetModule.LoadStylesheetModule(source, false, _compilation, newPrecedence);
            if (includedDoc is not null)
            {
                map[key] = includedDoc;
            }
            return includedDoc;
        }
        catch (XPathException e)
        {
            e.MaybeSetErrorCode("XTSE0165");
            if (e.HasErrorCode("SXXP0003"))
            {
                // Convert parsing errors to static errors
                e.SetErrorCode("XTSE0165");
            }
            else if (e.HasErrorCode("XTSE0180") && isImport)
            {
                e.SetErrorCode("XTSE0210");
            }
            e.MaybeSetLocation(location);
            if (!e.HasBeenReported)
            {
                _compilation.ReportError(e);
            }
            throw;
        }
        finally
        {
            // The Java's XML parser closes the input stream when it has read it; the port's
            // XmlReader leaves it open (CloseInput = false), so close the module's stream here,
            // or the file stays locked until the stream is finalized.
            if (source is StreamSource ss)
            {
                ss.Stream?.Dispose();
                ss.Reader?.Dispose();
            }
        }
    }

    private sealed class ParsedAttributes
    {
        public NamespaceUri? XPathDefaultNamespaceAtt { get; set; }
        public string? VersionAtt { get; set; }
        public string? XmlBaseAtt { get; set; }
        public string? UseWhenAtt { get; set; }
        public string? StaticAtt { get; set; }
        public bool HasShadowAttributes { get; set; }
    }

    private ParsedAttributes StartElementProcessAttributes(INodeName elemName, IAttributeMap attributes, NamespaceMap namespaces,
                                                           bool inXsltNamespace, NamespaceUri stdAttUri)
    {
        var inSaxonNamespace = elemName.HasUri(NamespaceUri.Saxon);
        var isXslRecord = elemName.Fingerprint == StandardNames.XslRecord;
        var pa = new ParsedAttributes();
        foreach (var att in attributes)
        {
            var attName = att.NodeName;
            attName.ObtainFingerprint(NamePool);
            var local = attName.LocalPart;
            var underscored = local.StartsWith("_", StringComparison.Ordinal) && !isXslRecord;
            if (local == "default-mode" && attName.HasUri(NamespaceUri.Xslt) != inXsltNamespace && !isXslRecord)
            {
                RegisterModeName(att.Value, namespaces);
            }
            if (attName.HasUri(stdAttUri))
            {
                ProcessAttributeLocal(att, local, pa);
                if (underscored && attName.HasUri(NamespaceUri.Null) && (inXsltNamespace || inSaxonNamespace))
                {
                    pa.HasShadowAttributes = true;
                }
            }
            else if (inSaxonNamespace || attName.HasUri(NamespaceUri.Saxon))
            {
                if (underscored)
                {
                    pa.HasShadowAttributes = true;
                }
            }
            else if (attName.HasUri(NamespaceUri.Xml) && local == "base")
            {
                pa.XmlBaseAtt = att.Value;
            }
        }
        return pa;
    }

    private static void ProcessAttributeLocal(AttributeInfo att, string local, ParsedAttributes pa)
    {
        switch (local)
        {
            case "xpath-default-namespace":
                pa.XPathDefaultNamespaceAtt = NamespaceUri.Of(att.Value);
                break;
            case "version":
                pa.VersionAtt = att.Value;
                break;
            case "use-when":
                pa.UseWhenAtt = att.Value;
                break;
            case "static":
                pa.StaticAtt = att.Value;
                break;
        }
    }

    private DocumentImpl? HandleXsltElement(INodeName elemName, JavaUri? baseUri, int fp, ParsedAttributes pa, IAttributeMap attributes,
                                            NamespaceMap namespaces, ILocation location)
    {
        DocumentImpl? includedDoc = null;
        if (fp == StandardNames.XslApplyTemplates)
        {
            RegisterModeName(attributes.GetValue("mode"), namespaces);
            return null;
        }
        if (_defaultNamespaceStack.Count == 1)
        {
            if (fp is StandardNames.XslStylesheet or StandardNames.XslTransform or StandardNames.XslPackage
                && _compilation.CompilerInfo.XsltVersion >= 40)
            {
                var fixedNamespacesAtt = attributes.GetValue("fixed-namespaces");
                if (fixedNamespacesAtt is not null)
                {
                    FixedNamespaces = ParseFixedNamespacesAtt(fixedNamespacesAtt, namespaces, baseUri);
                    PipelineConfiguration.SetComponent("FixedNamespaces", FixedNamespaces);
                }
            }
        }
        else if (_defaultNamespaceStack.Count == 2)
        {
            switch (fp)
            {
                case StandardNames.XslVariable:
                case StandardNames.XslParam:
                    if (pa.HasShadowAttributes)
                    {
                        // Re-read the static attribute, since it might have been set by a shadow attribute
                        pa.StaticAtt = attributes.GetValue("static");
                    }
                    if (pa.StaticAtt is not null && StyleElement.IsYes(Whitespace.Trim(pa.StaticAtt)))
                    {
                        ProcessStaticVariable(elemName, attributes, namespaces, location, baseUri, _precedence);
                    }
                    break;
                case StandardNames.XslInclude:
                case StandardNames.XslImport:
                    {
                        var href = attributes.GetValue("href");
                        var is40 = _compilation.CompilerInfo.XsltVersion >= 40;
                        includedDoc = ProcessIncludeImport(elemName, location, baseUri, href, fp == StandardNames.XslImport, is40);
                        break;
                    }
                case StandardNames.XslImportSchema:
                    _compilation.IsSchemaAware = true; // bug 3105
                    break;
                case StandardNames.XslUsePackage:
                    if (_precedence.Depth > 1)
                    {
                        throw new XPathException("xsl:use-package cannot appear in an imported stylesheet", "XTSE3008");
                    }
                    var name = attributes.GetValue("name");
                    var pversion = attributes.GetValue("package-version");
                    if (name is not null)
                    {
                        try
                        {
                            var use = new Trans.Packages.UsePack(name, pversion, location.SaveLocation());
                            _compilation.RegisterPackageDependency(use);
                        }
                        catch (XPathException)
                        {
                            // No action, error will be reported later.
                        }
                    }
                    break;
                case StandardNames.XslMode:
                    RegisterModeName(attributes.GetValue("name"), namespaces);
                    break;
                case StandardNames.XslTemplate:
                    RegisterModeNames(attributes.GetValue("mode"), namespaces);
                    break;
            }
        }
        return includedDoc;
    }

    private void RegisterModeName(string? modeAtt, INamespaceResolver nsResolver)
    {
        if (modeAtt is not null && !modeAtt.StartsWith("#", StringComparison.Ordinal))
        {
            try
            {
                var version = _versionStack.Count == 0 ? 30 : _versionStack.Peek();
                var qNameFormat = version >= 40 ? StructuredQName.Qupl : StructuredQName.Qul;
                _compilation.AllKnownModeNames.Add(StructuredQName.FromLexicalQName(modeAtt, false, qNameFormat, nsResolver));
            }
            catch (XPathException)
            {
                // Ignore the error; it will be reported later
            }
        }
    }

    private void RegisterModeNames(string? modeAtt, INamespaceResolver nsResolver)
    {
        if (modeAtt is not null)
        {
            foreach (var token in System.Text.RegularExpressions.Regex.Split(Whitespace.Trim(modeAtt), "[ \t\n\r]+"))
            {
                RegisterModeName(token, nsResolver);
            }
        }
    }

    private void ProcessStaticVariable(INodeName elemName, IAttributeMap attributes, INamespaceResolver nsResolver,
                                       ILocation location, JavaUri? baseUri, NestedIntegerValue precedence)
    {
        var nameStr = attributes.GetValue(NamespaceUri.Null, "name");
        var asStr = attributes.GetValue(NamespaceUri.Null, "as");
        var requiredStr = attributes.GetValue(NamespaceUri.Null, "required");
        var isRequired = requiredStr is not null && StyleElement.IsYes(Whitespace.Trim(requiredStr));

        if (FixedNamespaces is not null)
        {
            nsResolver = FixedNamespaces;
        }
        var staticContext = new UseWhenStaticContext(_compilation, nsResolver)
        {
            BaseUri = baseUri?.ToString(),
            ContainingLocation = new AttributeLocation(elemName.StructuredQName, NamespaceUri.Null.QName("as"), location),
        };
        var requiredType = SequenceType.AnySequence;
        var config = _compilation.Configuration;
        var languageLevel = config.XPathVersionForXslt;
        var coercionRules = CoercionRules.ForVersion(config, languageLevel);
        if (languageLevel == 30)
        {
            languageLevel = 305; // XPath 3.0 + XSLT extensions
        }
        staticContext.SetXPathLanguageLevel(languageLevel);
        if (asStr is not null)
        {
            var parser = new XPathParser(staticContext);
            requiredType = parser.ParseSequenceType(asStr, staticContext);
        }

        StructuredQName varName;
        try
        {
            var qNameFormat = languageLevel >= 40 ? StructuredQName.Qupl : StructuredQName.Qul;
            // A missing name is an invalid one (Java bug 128, SAXON-BUGS.md)
            varName = StructuredQName.FromLexicalQName(nameStr ?? "", false, qNameFormat, nsResolver);
        }
        catch (XPathException err)
        {
            throw CreateXPathException("Invalid variable name:" + nameStr + ". " + err.Message, err.ErrorCodeQName, location);
        }

        var isVariable = elemName.LocalPart == "variable";
        var isParam = elemName.LocalPart == "param";
        var isSupplied = isParam && _compilation.Parameters.ContainsKey(varName);
        var attLoc = new AttributeLocation(elemName.StructuredQName, NamespaceUri.Null.QName("select"), location);

        if (isParam)
        {
            if (isRequired && !isSupplied)
            {
                if (attributes.GetValue(NamespaceUri.Null, "select") is not null)
                {
                    throw CreateXPathException("Cannot supply a default value when required='yes'", NamespaceUri.Err.QName("XTSE0010"), attLoc);
                }
                throw CreateXPathException("No value was supplied for the required static parameter $" + varName.DisplayName,
                                           NamespaceUri.Err.QName("XTDE0050"), location);
            }

            if (isSupplied)
            {
                var suppliedValue = _compilation.Parameters.ConvertParameterValue(
                    varName, requiredType, languageLevel, staticContext.MakeEarlyEvaluationContext());
                _compilation.DeclareStaticVariable(varName, suppliedValue!.Materialize(), precedence, isParam);
            }
        }

        if (isVariable || !isSupplied)
        {
            var selectStr = attributes.GetValue(NamespaceUri.Null, "select");
            IGroundedValue value;
            if (selectStr is null)
            {
                if (isVariable)
                {
                    throw CreateXPathException("The select attribute is required for a static global variable",
                                               NamespaceUri.Err.QName("XTSE0010"), location);
                }
                if (!Cardinality.AllowsZero(requiredType.Cardinality))
                {
                    throw CreateXPathException("The parameter is implicitly required because it does not accept an "
                                               + "empty sequence, but no value has been supplied", NamespaceUri.Err.QName("XTDE0700"), location);
                }
                value = asStr is null ? StringValue.EmptyString : EmptySequence.Instance;
                _compilation.DeclareStaticVariable(varName, value, precedence, isParam);
            }
            else
            {
                try
                {
                    staticContext.ContainingLocation = attLoc;
                    value = EvaluateStatic(selectStr, location, staticContext).Materialize();
                }
                catch (XPathException e)
                {
                    throw CreateXPathException("Error in " + elemName.LocalPart + " expression. " + e.Message, e.ErrorCodeQName, attLoc);
                }
            }
            if (!ReferenceEquals(requiredType, SequenceType.AnySequence))
            {
                var displayName = varName.DisplayName;
                value = coercionRules.Coerce(value, requiredType, SequenceType.AnySequence, Configuration,
                                             () => new RoleDiagnostic(RoleDiagnostic.Variable, displayName, 0, "XTDE0050"), attLoc)
                                     .Materialize();
            }
            try
            {
                _compilation.DeclareStaticVariable(varName, value, precedence, isParam);
            }
            catch (XPathException e)
            {
                throw CreateXPathException(e.Message, e.ErrorCodeQName, attLoc);
            }
        }
    }

    private IAttributeMap ProcessShadowAttributes(INodeName elemName, IAttributeMap attributes, INamespaceResolver nsResolver,
                                                  ILocation location, JavaUri? baseUri)
    {
        var attMap = new Dictionary<INodeName, AttributeInfo>();
        foreach (var att in attributes)
        {
            attMap[att.NodeName] = att;
        }
        foreach (var att in attributes)
        {
            var attName = att.NodeName;
            var local = attName.LocalPart;
            var uri = attName.NamespaceUri;
            if (local.StartsWith("_", StringComparison.Ordinal) && (uri.IsEmpty || uri == NamespaceUri.Saxon) && local.Length >= 2)
            {
                var attLocation = new AttributeLocation(elemName.StructuredQName, attName.StructuredQName, location);
                var newValue = ProcessShadowAttribute(att.Value, baseUri?.ToString(), nsResolver, attLocation);
                var plainName = local.Substring(1);
                INodeName newName = uri.IsEmpty
                    ? new NoNamespaceName(plainName)
                    : new FingerprintedQName(attName.Prefix, NamespaceUri.Saxon, plainName);
                // if a corresponding attribute exists with no underscore, overwrite it. The attribute()
                // method ensures that the shadow attribute is processed after the original attribute.
                attMap[newName] = new AttributeInfo(newName, att.Type, newValue, att.Location, ReceiverOption.None);
                attMap.Remove(attName);
            }
        }
        IAttributeMap resultAtts = EmptyAttributeMap.Instance;
        foreach (var att in attMap.Values)
        {
            resultAtts = resultAtts.Put(new AttributeInfo(att.NodeName, att.Type, att.Value, att.Location, att.Properties));
        }
        return resultAtts;
    }

    private JavaUri? ProcessBaseUri(ILocation location, string? xmlBaseAtt)
    {
        var systemId = location.SystemId ?? SystemId;
        JavaUri? baseUri;
        if (systemId is null || systemId == _systemIdStack.Peek())
        {
            baseUri = _baseUriStack.Peek();
        }
        else
        {
            try
            {
                baseUri = new JavaUri(systemId);
            }
            catch (FormatException)
            {
                throw new XPathException("Invalid URI for stylesheet entity: " + systemId);
            }
        }
        if (xmlBaseAtt is not null)
        {
            try
            {
                baseUri = baseUri is null ? new JavaUri(xmlBaseAtt) : baseUri.Resolve(xmlBaseAtt);
            }
            catch (Exception e) when (e is ArgumentException or FormatException)
            {
                throw new XPathException("Invalid URI in xml:base attribute: " + xmlBaseAtt + ". " + e.Message);
            }
        }
        _baseUriStack.Push(baseUri);
        _systemIdStack.Push(systemId);
        return baseUri;
    }

    private static int ProcessVersionAttribute(string version)
    {
        var cr = BigDecimalValue.MakeDecimalValue(version, true);
        if (cr is ValidationFailure)
        {
            throw new XPathException("Invalid version number: " + version, "XTSE0110");
        }
        var d = (DecimalValue)cr.AsAtomic();
        return unchecked((int)d.ToBigDecimal().Multiply(BigDecimal.ValueOf(10)).ToLong());
    }

    private string ProcessShadowAttribute(string expression, string? baseUri, INamespaceResolver nsResolver, AttributeLocation loc)
    {
        if (FixedNamespaces is not null)
        {
            nsResolver = FixedNamespaces;
        }
        var staticContext = new UseWhenStaticContext(_compilation, nsResolver)
        {
            BaseUri = baseUri,
            ContainingLocation = loc,
        };
        SetNamespaceBindings(staticContext);
        var expr = AttributeValueTemplate.Make(expression, staticContext);
        expr = TypeCheck(expr, staticContext);
        var stackFrameMap = AllocateSlots(expression, expr);
        var dynamicContext = MakeDynamicContext(staticContext);
        dynamicContext.OpenStackFrame(stackFrameMap);
        return expr.EvaluateAsString(dynamicContext).ToString();
    }

    private XPathException CreateXPathException(string message, StructuredQName? errorCode, ILocation location)
    {
        var err = new XPathException(message).WithErrorCode(errorCode).WithLocation(location.SaveLocation()).AsStaticError();
        _compilation.CompilerInfo.ErrorReporter.Report(new XmlProcessingException(err));
        err.HasBeenReported = true;
        return err;
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _defaultNamespaceStack.Pop();
        if (_depthOfHole > 0)
        {
            _depthOfHole--;
        }
        else
        {
            _systemIdStack.Pop();
            _baseUriStack.Pop();
            _versionStack.Pop();
            NextReceiver.EndElement();
        }
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (_depthOfHole == 0)
        {
            NextReceiver.Characters(chars, location, properties);
        }
    }

    /// <summary>Drops processing instructions.</summary>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        // these are ignored in a stylesheet
    }

    /// <summary>Drops comments.</summary>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        // these are ignored in a stylesheet
    }

    private bool EvaluateUseWhen(string expression, AttributeLocation location, string? baseUri, INamespaceResolver nsResolver)
    {
        if (FixedNamespaces is not null)
        {
            nsResolver = FixedNamespaces;
        }
        var staticContext = new UseWhenStaticContext(_compilation, nsResolver)
        {
            BaseUri = baseUri,
            ContainingLocation = location,
        };
        SetNamespaceBindings(staticContext);
        var expr = ExpressionTool.Make(expression, staticContext, 0, Tokenizer.EndOfInput);
        expr.SetRetainedStaticContext(staticContext.MakeRetainedStaticContext());
        expr = TypeCheck(expr, staticContext);
        var stackFrameMap = AllocateSlots(expression, expr);
        var dynamicContext = MakeDynamicContext(staticContext);
        dynamicContext.OpenStackFrame(stackFrameMap);
        return expr.EffectiveBooleanValue(dynamicContext);
    }

    private NamespaceMap ParseFixedNamespacesAtt(string att, NamespaceMap nsContext, JavaUri? baseUri)
    {
        var nsMap = NamespaceMap.Empty;
        foreach (var s in att.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries))
        {
            switch (s)
            {
                case "#standard":
                    nsMap = nsMap.Put("xsl", NamespaceUri.Xslt).Put("xs", NamespaceUri.Schema).Put("fn", NamespaceUri.Fn)
                                 .Put("map", NamespaceUri.MapFunctions).Put("array", NamespaceUri.ArrayFunctions).Put("math", NamespaceUri.Math);
                    break;
                case "xsl":
                    nsMap = nsMap.Put("xsl", NamespaceUri.Xslt);
                    break;
                case "xs":
                    nsMap = nsMap.Put("xs", NamespaceUri.Schema);
                    break;
                case "fn":
                    nsMap = nsMap.Put("fn", NamespaceUri.Fn);
                    break;
                case "map":
                    nsMap = nsMap.Put("map", NamespaceUri.MapFunctions);
                    break;
                case "array":
                    nsMap = nsMap.Put("array", NamespaceUri.ArrayFunctions);
                    break;
                case "math":
                    nsMap = nsMap.Put("math", NamespaceUri.Math);
                    break;
                default:
                    if (NameChecker.IsValidNCName(s))
                    {
                        var uri = nsContext.GetNamespaceUri(s)
                                  ?? throw new XPathException("Namespace prefix " + s + " has not been declared");
                        nsMap = nsMap.Put(s, uri);
                    }
                    else
                    {
                        var eq = s.IndexOf('=');
                        if (eq > 0 && eq + 1 < s.Length && NameChecker.IsValidNCName(s.Substring(0, eq)))
                        {
                            nsMap = nsMap.Put(s.Substring(0, eq), NamespaceUri.Of(s.Substring(eq + 1)));
                        }
                        else
                        {
                            // A document: the namespaces in scope on its outermost element
                            var config = Configuration;
                            var resolver = _compilation.CompilerInfo.ResourceResolver;
                            var baseUriStr = baseUri?.ToString();
                            var key = DocumentFn.ComputeStylesheetDocumentKey(s, baseUriStr, _compilation.PackageData);
                            if (_compilation.StylesheetModules.TryGetValue(key, out var loaded))
                            {
                                var outer = Navigator.GetOutermostElement(loaded);
                                nsMap = nsMap.AddAll(outer!.AllNamespaces!);
                            }
                            else
                            {
                                var request = new ResourceRequest
                                {
                                    RelativeUri = s,
                                    BaseUri = baseUriStr,
                                    Uri = key.AbsoluteUri,
                                    Nature = ResourceRequest.XsltNature,
                                    Purpose = ResourceRequest.AnyPurpose,
                                };
                                var source = request.Resolve(resolver, config.ResourceResolver, new DirectResourceResolver(config))
                                             ?? throw new XPathException("Unable to resolve URI " + s + " in fixed-namespaces attribute ", "XTSE0165");
                                ITreeInfo tree;
                                try
                                {
                                    tree = config.BuildDocumentTree(source, config.ParseOptions);
                                }
                                finally
                                {
                                    // As for a module: the Java's parser closes the stream it read
                                    (source as StreamSource)?.Stream?.Dispose();
                                }
                                var outer = Navigator.GetOutermostElement(tree);
                                nsMap = nsMap.AddAll(outer!.AllNamespaces!);
                            }
                        }
                    }
                    break;
            }
        }
        return nsMap;
    }

    private static SlotManager AllocateSlots(string expression, Expression expr)
    {
        var stackFrameMap = new SlotManager();
        if (expression.IndexOf('$') >= 0)
        {
            ExpressionTool.AllocateSlots(expr, stackFrameMap.NumberOfVariables, stackFrameMap);
        }
        return stackFrameMap;
    }

    private void SetNamespaceBindings(UseWhenStaticContext staticContext)
    {
        staticContext.DefaultElementNamespace = NamespaceUri.Null;
        // The stack enumerates from the top down.
        foreach (var uri in _defaultNamespaceStack)
        {
            if (uri is not null)
            {
                staticContext.DefaultElementNamespace = uri;
                break;
            }
        }
    }

    private Expression TypeCheck(Expression expr, UseWhenStaticContext staticContext)
    {
        var cit = Configuration.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional);
        var visitor = ExpressionVisitor.Make(staticContext);
        return expr.TypeCheck(visitor, cit);
    }

    private XPathContextMajor MakeDynamicContext(UseWhenStaticContext staticContext)
    {
        var controller = new Controller(Configuration, new Executable(Configuration));
        controller.Executable!.FunctionLibrary = (FunctionLibraryList)staticContext.FunctionLibrary;
        // (The Java blocks external documents for XPath versions before 3.0, which XSLT 3.0 never uses.)
        controller.SetCurrentDateTime(_currentDateTime);
        return controller.NewXPathContext().NewCleanContext();
    }

    /// <summary>Evaluates a static expression, such as the value of a static variable.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="location">Where it is.</param>
    /// <param name="staticContext">Its static context.</param>
    /// <exception cref="XPathException">An error compiling or evaluating it.</exception>
    public IGroundedValue EvaluateStatic(string expression, ILocation location, UseWhenStaticContext staticContext)
    {
        if (staticContext is null)
        {
            throw new ArgumentNullException(nameof(staticContext));
        }
        SetNamespaceBindings(staticContext);
        var expr = ExpressionTool.Make(expression, staticContext, 0, Tokenizer.EndOfInput);
        expr = TypeCheck(expr, staticContext);
        var stackFrameMap = new SlotManager();
        ExpressionTool.AllocateSlots(expr, stackFrameMap.NumberOfVariables, stackFrameMap);
        var dynamicContext = MakeDynamicContext(staticContext);
        dynamicContext.OpenStackFrame(stackFrameMap);
        return SequenceTool.ToGroundedValue(expr.Iterate(dynamicContext));
    }
}
