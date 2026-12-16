// Ported from net/sf/saxon/s9api/Xslt30Transformer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon;
using Saxon.Event;
using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Serialize;
using Saxon.Trans;
using Saxon.Type.Coercion;

namespace Sagain.Api;

/// <summary>
/// Runs a compiled stylesheet in any of XSLT 3.0's ways: applying templates, calling a named
/// template, or calling a function. Make one with <see cref="XsltExecutable.Load30"/>.
/// (Java <c>Xslt30Transformer</c>.)
/// </summary>
public class Xslt30Transformer : AbstractXsltTransformer
{
    private readonly GlobalParameterSet _globalParameterSet = new();
    private bool _primed;
    private IItem? _globalContextItem;
    private bool _alreadyStripped;

    internal Xslt30Transformer(Processor processor, XsltController controller)
        : base(processor, controller)
    {
    }

    /// <summary>Sets the global context item, which global variables see as the context
    /// item. A node is given the stylesheet's whitespace stripping.</summary>
    /// <param name="globalContextItem">The item, or null for none.</param>
    /// <exception cref="InvalidOperationException">The stylesheet has already been run.</exception>
    public void SetGlobalContextItem(XdmItem? globalContextItem) => SetGlobalContextItem(globalContextItem, false);

    /// <summary>Sets the global context item.</summary>
    /// <param name="globalContextItem">The item, or null for none.</param>
    /// <param name="alreadyStripped">Whether a node already has the stylesheet's whitespace stripping.</param>
    /// <exception cref="InvalidOperationException">The stylesheet has already been run.</exception>
    public void SetGlobalContextItem(XdmItem? globalContextItem, bool alreadyStripped)
    {
        lock (this)
        {
            if (_primed)
            {
                throw new InvalidOperationException("Stylesheet has already been evaluated");
            }
            _globalContextItem = globalContextItem?.UnderlyingValue;
            _alreadyStripped = alreadyStripped;
        }
    }

    /// <summary>
    /// The global context item, which global variables see as the context item, or null. A node
    /// is given the stylesheet's whitespace stripping.
    /// </summary>
    /// <exception cref="InvalidOperationException">On set: the stylesheet has already been run.</exception>
    public XdmItem? GlobalContextItem
    {
        get => XdmItem.WrapItem(_globalContextItem);
        set => SetGlobalContextItem(value);
    }

    /// <summary>
    /// The base output URI: where the principal result is taken to be written, and the base for
    /// the <c>href</c> of <c>xsl:result-document</c>.
    /// </summary>
#pragma warning disable CA1056 // A string, as in SaxonCS
    public string? BaseOutputURI
#pragma warning restore CA1056
    {
        get => BaseOutputUriString;
        set => BaseOutputUriString = value;
    }

    /// <summary>The controller of the transformation: <see cref="AbstractXsltTransformer.UnderlyingController"/>.</summary>
    internal XsltController GetUnderlyingController => UnderlyingController;

    /// <summary>Sets the stylesheet parameters (<c>xsl:param</c> at the top level).</summary>
    /// <param name="parameters">The values, by name.</param>
    /// <exception cref="InvalidOperationException">The stylesheet has already been run.</exception>
    public void SetStylesheetParameters<T>(IDictionary<QName, T> parameters)
        where T : XdmValue
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        lock (this)
        {
            if (_primed)
            {
                throw new InvalidOperationException("Stylesheet has already been evaluated");
            }
            foreach (var param in parameters)
            {
                _globalParameterSet.Put(param.Key.StructuredQName, param.Value.UnderlyingValue);
            }
        }
    }

    private void Prime()
    {
        if (!_primed)
        {
            try
            {
                _controller.SetGlobalContextItem(_globalContextItem, _alreadyStripped);
                _controller.InitializeController(_globalParameterSet);
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
        _primed = true;
    }

    /// <summary>Sets the parameters of the initial template, or of the templates the initial
    /// mode matches.</summary>
    /// <param name="parameters">The values, by name.</param>
    /// <param name="tunnel">Whether they are tunnel parameters.</param>
    public void SetInitialTemplateParameters<T>(IDictionary<QName, T> parameters, bool tunnel)
        where T : XdmValue
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        var templateParams = new Dictionary<StructuredQName, ISequence>();
        foreach (var entry in parameters)
        {
            templateParams[entry.Key.StructuredQName] = entry.Value.UnderlyingValue;
        }
        _controller.SetInitialTemplateParameters(templateParams, tunnel);
    }

    private SaxonApiException Report(XPathException e)
    {
        if (!e.HasBeenReported)
        {
            UnderlyingController.ErrorReporter.Report(new XmlProcessingException(e));
        }
        return new SaxonApiException(e);
    }

    /// <summary>Applies templates in the initial mode to a source document.</summary>
    /// <param name="source">The source.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">A dynamic error; XTDE0044 if the source is null.</exception>
    public void ApplyTemplates(Source? source, IDestination destination)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        if (source is null)
        {
            throw new SaxonApiException(new XPathException("No initial match selection supplied", "XTDE0044"));
        }
        lock (this)
        {
            _controller.OpenTraceEpisode();
            Prime();
            try
            {
                var sOut = GetDestinationReceiver(_controller, destination);
                ApplyTemplatesToSource(source, sOut);
                destination.CloseAndNotify();
            }
            catch (XPathException e)
            {
                throw Report(e);
            }
            finally
            {
                _controller.CloseTraceEpisode();
            }
        }
    }

    /// <summary>Applies templates in the initial mode to a source document, returning the raw result.</summary>
    /// <param name="source">The source.</param>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public XdmValue ApplyTemplates(Source source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        var raw = new RawDestination();
        ApplyTemplates(source, raw);
        return raw.XdmValue;
    }

    /// <summary>Applies templates in the initial mode to a document read from a stream.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public void ApplyTemplates(Stream input, IDestination destination) => ApplyTemplates(MakeSource(input, null), destination);

    /// <summary>Applies templates in the initial mode to a document read from a stream.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it.</param>
    /// <param name="baseUri">The document's base URI.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public void ApplyTemplates(Stream input, Uri baseUri, IDestination destination) =>
        ApplyTemplates(MakeSource(input, baseUri), destination);

    /// <summary>Applies templates in the initial mode to a document read from a reader.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public void ApplyTemplates(TextReader input, IDestination destination) => ApplyTemplates(MakeSource(input, null), destination);

    /// <summary>Applies templates in the initial mode to a document read from a reader.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it.</param>
    /// <param name="baseUri">The document's base URI.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public void ApplyTemplates(TextReader input, Uri baseUri, IDestination destination) =>
        ApplyTemplates(MakeSource(input, baseUri), destination);

    /// <summary>Applies templates in the initial mode to a document read from a stream, returning the raw result.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it.</param>
    /// <param name="baseUri">The document's base URI.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public XdmValue ApplyTemplates(Stream input, Uri baseUri) => ApplyTemplates(MakeSource(input, baseUri));

    /// <summary>Applies templates in the initial mode to a document read from a reader, returning the raw result.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it.</param>
    /// <param name="baseUri">The document's base URI.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public XdmValue ApplyTemplates(TextReader input, Uri baseUri) => ApplyTemplates(MakeSource(input, baseUri));

    /// <summary>
    /// Applies templates in the initial mode to a document an <see cref="System.Xml.XmlReader"/>
    /// parses, with its own settings. The base URI is the reader's.
    /// </summary>
    /// <param name="input">The reader. The caller closes it.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public void ApplyTemplates(System.Xml.XmlReader input, IDestination destination) => ApplyTemplates(MakeSource(input), destination);

    /// <summary>
    /// Applies templates in the initial mode to a document an <see cref="System.Xml.XmlReader"/>
    /// parses, returning the raw result.
    /// </summary>
    /// <param name="input">The reader. The caller closes it.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public XdmValue ApplyTemplates(System.Xml.XmlReader input) => ApplyTemplates(MakeSource(input));

    /// <summary>Parses a document from a stream, makes it the global context item, and applies
    /// templates to it.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public void Transform(Stream input, IDestination destination) => Transform(MakeSource(input, null), destination);

    /// <summary>Parses a document from a stream, makes it the global context item, and applies
    /// templates to it.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it.</param>
    /// <param name="baseUri">The document's base URI.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or a dynamic error.</exception>
    public void Transform(Stream input, Uri baseUri, IDestination destination) => Transform(MakeSource(input, baseUri), destination);

    /// <summary>Parses a source document, makes it the global context item, and applies
    /// templates to it.</summary>
    /// <param name="source">The source.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">A dynamic error; XTDE0044 if the source is null.</exception>
    public void Transform(Source? source, IDestination destination)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        if (source is null)
        {
            throw new SaxonApiException(new XPathException("No initial match selection supplied", "XTDE0044"));
        }
        lock (this)
        {
            Prime();
            try
            {
                var sourceNode = _controller.MakeSourceTree(source);
                _controller.SetGlobalContextItem(sourceNode);
                var sOut = GetDestinationReceiver(_controller, destination);
                _controller.ApplyTemplates(sourceNode, sOut);
                destination.CloseAndNotify();
            }
            catch (XPathException e)
            {
                throw Report(e);
            }
        }
    }

    /// <summary>Applies templates in the initial mode to a sequence of items.</summary>
    /// <param name="selection">The items.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public void ApplyTemplates(XdmValue selection, IDestination destination)
    {
        if (selection is null)
        {
            throw new ArgumentNullException(nameof(selection));
        }
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        lock (this)
        {
            _controller.OpenTraceEpisode();
            Prime();
            try
            {
                var sOut = GetDestinationReceiver(_controller, destination);
                if (_baseOutputUriWasSet)
                {
                    sOut.SystemId = BaseOutputUriString;
                }
                _controller.ApplyTemplates(selection.UnderlyingValue, sOut);
                destination.CloseAndNotify();
            }
            catch (XPathException e)
            {
                throw Report(e);
            }
            finally
            {
                _controller.CloseTraceEpisode();
            }
        }
    }

    /// <summary>Applies templates in the initial mode to a sequence of items, returning the raw result.</summary>
    /// <param name="selection">The items.</param>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public XdmValue ApplyTemplates(XdmValue selection)
    {
        if (selection is null)
        {
            throw new ArgumentNullException(nameof(selection));
        }
        var raw = new RawDestination();
        ApplyTemplates(selection, raw);
        return raw.XdmValue;
    }

    /// <summary>Calls a named template; null calls <c>xsl:initial-template</c>.</summary>
    /// <param name="templateName">The template's name, or null.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">A dynamic error; XTDE0040 if there's no such public template.</exception>
    public void CallTemplate(QName? templateName, IDestination destination)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        lock (this)
        {
            _controller.OpenTraceEpisode();
            Prime();
            templateName ??= new QName("xsl", Saxon.Lib.NamespaceConstant.Xslt, "initial-template");
            try
            {
                var sOut = GetDestinationReceiver(_controller, destination);
                if (_baseOutputUriWasSet)
                {
                    sOut.SystemId = BaseOutputUriString;
                }
                _controller.CallTemplate(templateName.StructuredQName, sOut);
                destination.CloseAndNotify();
            }
            catch (XPathException e)
            {
                destination.CloseAndNotify();
                throw Report(e);
            }
            finally
            {
                _controller.CloseTraceEpisode();
            }
        }
    }

    /// <summary>Calls a named template, returning the raw result; null calls <c>xsl:initial-template</c>.</summary>
    /// <param name="templateName">The template's name, or null.</param>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public XdmValue CallTemplate(QName? templateName)
    {
        var dest = new RawDestination();
        CallTemplate(templateName, dest);
        return dest.XdmValue;
    }

    /// <summary>Calls a public stylesheet function, returning its result.</summary>
    /// <param name="function">The function's name.</param>
    /// <param name="arguments">The arguments, converted to the declared types by the function
    /// conversion rules.</param>
    /// <exception cref="SaxonApiException">A dynamic error; XTDE0041 if there's no such public function.</exception>
    public XdmValue CallFunction(QName function, XdmValue[] arguments)
    {
        if (function is null)
        {
            throw new ArgumentNullException(nameof(function));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        lock (this)
        {
            _controller.OpenTraceEpisode();
            Prime();
            try
            {
                var f = GetFunctionComponent(function, arguments);
                var uf = (UserFunction)f.Actor;
                var vr = TypeCheckFunctionArguments(uf, arguments);
                var context = _controller.NewXPathContext();
                context.SetCurrentComponent(f);
                context.TemporaryOutputState = StandardNames.XslFunction;
                context.CurrentOutputUri = null;
                return XdmValue.Wrap(uf.Call(context, vr).Materialize());
            }
            catch (XPathException e)
            {
                throw Report(e);
            }
            finally
            {
                _controller.CloseTraceEpisode();
            }
        }
    }

    /// <summary>Calls a public stylesheet function, sending its result to a destination.</summary>
    /// <param name="function">The function's name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="destination">Where the result goes.</param>
    /// <exception cref="SaxonApiException">A dynamic error; XTDE0041 if there's no such public function.</exception>
    /// <remarks>The Java evaluates the function body in push mode; the port evaluates it and
    /// sends the items, which gives the same result.</remarks>
    public void CallFunction(QName function, XdmValue[] arguments, IDestination destination)
    {
        if (function is null)
        {
            throw new ArgumentNullException(nameof(function));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        lock (this)
        {
            _controller.OpenTraceEpisode();
            Prime();
            try
            {
                var f = GetFunctionComponent(function, arguments);
                var uf = (UserFunction)f.Actor;
                var vr = TypeCheckFunctionArguments(uf, arguments);
                var context = _controller.NewXPathContext();
                context.SetCurrentComponent(f);
                context.TemporaryOutputState = StandardNames.XslFunction;
                context.CurrentOutputUri = null;
                var parameters = _controller.Executable!.PrimarySerializationProperties;
                var receiver = destination.GetReceiver(_controller.MakePipelineConfiguration(), parameters);
                var output = new ComplexContentOutputter(receiver);
                output.Open();
                using (var iter = uf.Call(context, vr).Iterate())
                {
                    for (var item = iter.Next(); item is not null; item = iter.Next())
                    {
                        output.Append(item, Loc.None, ReceiverOption.AllNamespaces);
                    }
                }
                output.Close();
            }
            catch (XPathException e)
            {
                UnderlyingController.ErrorReporter.Report(new XmlProcessingException(e));
                throw new SaxonApiException(e);
            }
            finally
            {
                _controller.CloseTraceEpisode();
            }
            destination.CloseAndNotify();
        }
    }

    private Component GetFunctionComponent(QName function, XdmValue[] arguments)
    {
        var fName = new SymbolicName.F(function.StructuredQName, arguments.Length);
        var pss = (PreparedStylesheet)_controller.Executable!;
        var f = pss.GetComponent(fName);
        if (f is null)
        {
            throw new XPathException("No public function with name " + function.EQName +
                                     " and arity " + arguments.Length + " has been declared in the stylesheet", "XTDE0041");
        }
        if (f.Visibility is not (Visibility.Final or Visibility.Public))
        {
            throw new XPathException("Cannot invoke " + fName + " externally, because it is not public", "XTDE0041");
        }
        return f;
    }

    private ISequence[] TypeCheckFunctionArguments(UserFunction uf, XdmValue[] arguments)
    {
        var config = _processor.Implementation;
        var version = _controller.Executable!.TopLevelPackage!.HostLanguageVersion;
        var coercionRules = CoercionRules.ForVersion(config, version);
        var parameters = uf.ParameterDefinitions;
        var vr = new ISequence[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            var type = parameters[i].RequiredType;
            IGroundedValue v = arguments[i].UnderlyingValue;
            if (!type.Matches(v))
            {
                var pos = i;
                RoleDiagnostic Role() => new(RoleDiagnostic.Function, uf.FunctionName!.DisplayName, pos);
                v = coercionRules.Coerce(v, type, Saxon.Value.SequenceType.AnySequence, config, Role, Loc.None).Materialize();
            }
            vr[i] = v;
        }
        return vr;
    }

    /// <summary>A destination that takes a document, and transforms it to a final destination
    /// when it is closed: applying templates to it in the initial mode.</summary>
    /// <param name="finalDestination">Where the result of the transformation goes.</param>
    public IDestination AsDocumentDestination(IDestination finalDestination) =>
        new DocumentDestination(this, finalDestination ?? throw new ArgumentNullException(nameof(finalDestination)));

    private sealed class DocumentDestination(Xslt30Transformer owner, IDestination finalDestination) : AbstractDestination
    {
        private SequenceNormalizerWithSpaceSeparator? _receiver;

        internal override IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties)
        {
            var rt = owner.GetReceivingTransformer(owner._controller, owner._globalParameterSet, finalDestination);
            return _receiver = new SequenceNormalizerWithSpaceSeparator(rt);
        }

        public override void Close()
        {
            try
            {
                _receiver?.Close();
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
    }

    /// <summary>A serializer with the stylesheet's output properties.</summary>
    public Serializer NewSerializer()
    {
        var serializer = _processor.NewSerializer();
        serializer.SetOutputProperties(_controller.Executable!.PrimarySerializationProperties);
        return serializer;
    }

    /// <summary>A serializer with the stylesheet's output properties, writing to a file whose
    /// URI becomes the base output URI.</summary>
    /// <param name="file">The file.</param>
    public Serializer NewSerializer(FileInfo file)
    {
        if (file is null)
        {
            throw new ArgumentNullException(nameof(file));
        }
        var serializer = _processor.NewSerializer(file);
        serializer.SetOutputProperties(_controller.Executable!.PrimarySerializationProperties);
        BaseOutputUriString = new Uri(file.FullName).AbsoluteUri;
        return serializer;
    }

    /// <summary>A serializer with the stylesheet's output properties, writing to a writer.</summary>
    /// <param name="writer">The writer.</param>
    public Serializer NewSerializer(TextWriter writer)
    {
        var serializer = NewSerializer();
        serializer.SetOutputWriter(writer);
        return serializer;
    }

    /// <summary>A serializer with the stylesheet's output properties, writing to a stream.</summary>
    /// <param name="stream">The stream.</param>
    public Serializer NewSerializer(Stream stream)
    {
        var serializer = NewSerializer();
        serializer.SetOutputStream(stream);
        return serializer;
    }
}
