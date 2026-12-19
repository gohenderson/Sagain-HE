// Ported from net/sf/saxon/s9api/XsltTransformer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Event;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>
/// Runs a compiled stylesheet in the XSLT 1.0 and 2.0 style: set a source and a destination,
/// then transform; it is also a destination, which transforms the document sent to it.
/// Make one with <see cref="XsltExecutable.Load"/>. (Java <c>XsltTransformer</c>.)
/// </summary>
public class XsltTransformer : AbstractXsltTransformer, IReceiverDestination
{
    private GlobalParameterSet _parameters = new();
    private Source? _initialSource;
    private INodeInfo? _initialNode;
    private readonly DestinationHelper _destinationHelper;

    internal XsltTransformer(Processor processor, XsltController controller)
        : base(processor, controller)
    {
        _destinationHelper = new DestinationHelper(this);
    }

    /// <inheritdoc/>
    public Uri? DestinationBaseUri { get; set; }

    /// <inheritdoc/>
    public void OnClose(Action listener) => _destinationHelper.OnClose(listener);

    /// <inheritdoc/>
    public void CloseAndNotify() => _destinationHelper.CloseAndNotify();

    /// <summary>The named template to start with, or null to apply templates to the source
    /// (or, with no source, to call <c>xsl:initial-template</c>).</summary>
    public QName? InitialTemplate { get; set; }

    /// <summary>The source: a <see cref="StreamSource"/> to parse, or a node.</summary>
    public Source? Source
    {
        get => _initialSource;
        set
        {
            _initialSource = value;
            _initialNode = null;
        }
    }

    /// <summary>The node to apply templates to, whose root becomes the global context item;
    /// null clears it.</summary>
    /// <exception cref="SaxonApiUncheckedException">The node can't be the global context item.</exception>
    public XdmNode? InitialContextNode
    {
        get => _initialNode is null ? null : (XdmNode)XdmValue.Wrap(_initialNode);
        set
        {
            try
            {
                _initialSource = null;
                if (value is null)
                {
                    _initialNode = null;
                    _controller.SetGlobalContextItem(null);
                }
                else
                {
                    _initialNode = value.UnderlyingNode;
                    _controller.SetGlobalContextItem(value.UnderlyingNode.Root);
                }
            }
            catch (XPathException e)
            {
                throw new SaxonApiUncheckedException(e);
            }
        }
    }

    /// <summary>Sets a stylesheet parameter; null removes it.</summary>
    /// <param name="name">The parameter's name.</param>
    /// <param name="value">The value, or null.</param>
    public void SetParameter(QName name, XdmValue? value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        lock (this)
        {
            _parameters.Put(name.StructuredQName, value?.UnderlyingValue);
        }
    }

    /// <summary>Removes all the stylesheet parameters.</summary>
    public void ClearParameters()
    {
        lock (this)
        {
            _parameters = new GlobalParameterSet();
        }
    }

    /// <summary>The value of a stylesheet parameter, or null.</summary>
    /// <param name="name">The parameter's name.</param>
    public XdmValue? GetParameter(QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        lock (this)
        {
            var oval = _parameters.Get(name.StructuredQName);
            return oval is null ? null : XdmValue.Wrap(oval);
        }
    }

    /// <summary>Where the result goes.</summary>
    public IDestination? Destination { get; set; }

    /// <summary>
    /// The base output URI: where the principal result is taken to be written, and the base for
    /// the <c>href</c> of <c>xsl:result-document</c>.
    /// </summary>
    public Uri? BaseOutputUri
    {
        get => BaseOutputUriString is { } uri ? new Uri(uri, UriKind.RelativeOrAbsolute) : null;
        set => BaseOutputUriString = value?.ToString();
    }

    /// <summary>The controller of the transformation: <see cref="AbstractXsltTransformer.UnderlyingController"/>.</summary>
    internal XsltController Implementation => UnderlyingController;

    /// <summary>The transformer as a destination, which transforms what it is sent.</summary>
    public IDestination UnderlyingDestination => this;

    /// <summary>Sets the source to a document read from a stream.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it after the transformation.</param>
    /// <param name="baseUri">The document's base URI.</param>
    public void SetInputStream(Stream input, Uri baseUri) => Source = MakeSource(input, baseUri);

    /// <summary>Sets the source to a document read from a reader.</summary>
    /// <param name="input">The document, as lexical XML. The caller closes it after the transformation.</param>
    /// <param name="baseUri">The document's base URI.</param>
    public void SetInputTextReader(TextReader input, Uri baseUri) => Source = MakeSource(input, baseUri);

    /// <summary>Runs the transformation, sending the result to a destination.</summary>
    /// <param name="destination">Where the result goes; it becomes <see cref="Destination"/>.</param>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public void Run(IDestination destination)
    {
        Destination = destination ?? throw new ArgumentNullException(nameof(destination));
        Transform();
    }

    /// <summary>Runs the transformation, sending the result to <see cref="Destination"/>: <see cref="Transform()"/>.</summary>
    /// <exception cref="InvalidOperationException">There's no destination.</exception>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public void Run() => Transform();

    /// <summary>Runs the transformation.</summary>
    /// <exception cref="InvalidOperationException">There's no destination.</exception>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public void Transform()
    {
        lock (this)
        {
            var destination = Destination ?? throw new InvalidOperationException("No destination has been supplied");
            INodeInfo? initialSelection = _initialNode;
            var reset = false;
            try
            {
                var output = GetDestinationReceiver(_controller, destination);
                var gcr = _controller.Executable!.GlobalContextRequirement;
                if ((gcr is null || gcr.ContextValueOptionality != Optionality.Prohibited) &&
                    (initialSelection is not null || _initialSource is not null))
                {
                    if (initialSelection is null)
                    {
                        initialSelection = _controller.MakeSourceTree(_initialSource!);
                    }
                    reset = MaybeSetGlobalContextItem(initialSelection);
                }
                if (_baseOutputUriWasSet)
                {
                    output.SystemId = BaseOutputUriString;
                }
                _controller.InitializeController(_parameters);
                _controller.OpenTraceEpisode();
                if (InitialTemplate is not null)
                {
                    _controller.CallTemplate(InitialTemplate.StructuredQName, output);
                }
                else if (initialSelection is not null)
                {
                    _controller.ApplyTemplates(initialSelection, output);
                }
                else
                {
                    _controller.CallTemplate(new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"), output);
                }
                destination.CloseAndNotify();
            }
            catch (XPathException e)
            {
                if (!e.HasBeenReported)
                {
                    UnderlyingController.ErrorReporter.Report(new XmlProcessingException(e));
                    e.HasBeenReported = true;
                }
                throw new SaxonApiException(e);
            }
            finally
            {
                if (reset)
                {
                    _controller.ClearGlobalContextItem();
                }
                _controller.CloseTraceEpisode();
            }
        }
    }

    private bool MaybeSetGlobalContextItem(IItem item)
    {
        if (_controller.GlobalContextValue is null)
        {
            _controller.SetGlobalContextItem(item, true);
            return true;
        }
        return false;
    }

    /// <summary>A receiver that builds a document from the events sent to it, and transforms
    /// it to <see cref="Destination"/> when it is closed.</summary>
    /// <param name="pipe">The pipeline configuration.</param>
    /// <param name="properties">Not used.</param>
    /// <exception cref="InvalidOperationException">There's no destination.</exception>
    IReceiver IReceiverDestination.GetReceiver(PipelineConfiguration pipe, SerializationProperties properties)
    {
        var destination = Destination ?? throw new InvalidOperationException("No destination has been supplied");
        var rt = GetReceivingTransformer(_controller, _parameters, destination);
        return new SequenceNormalizerWithSpaceSeparator(rt) { PipelineConfiguration = pipe };
    }

    /// <summary>Does nothing: the transformation runs when its receiver is closed.</summary>
    public void Close()
    {
    }
}
