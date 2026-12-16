// Ported from net/sf/saxon/s9api/XsltExecutable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon;
using Saxon.Value;

namespace Sagain.Api;

/// <summary>
/// A compiled stylesheet, which can be run many times, each run with its own transformer.
/// (Java <c>XsltExecutable</c>.)
/// </summary>
/// <remarks>Saxon-HE has no schemas and can't export stylesheets, so there is no
/// <c>getImportedSchema</c> or <c>export</c>.</remarks>
public class XsltExecutable
{
    private readonly PreparedStylesheet _preparedStylesheet;

    internal XsltExecutable(Processor processor, PreparedStylesheet preparedStylesheet, int xsltVersion)
    {
        Processor = processor;
        _preparedStylesheet = preparedStylesheet;
        XsltVersion = xsltVersion;
    }

    /// <summary>The processor.</summary>
    public Processor Processor { get; }

    /// <summary>The XSLT version it was compiled for: 30 or 40.</summary>
    public int XsltVersion { get; }

    /// <summary>A transformer in the XSLT 1.0 and 2.0 style, starting with the stylesheet's
    /// default initial template if it names one.</summary>
    public XsltTransformer Load()
    {
        var xt = new XsltTransformer(Processor, _preparedStylesheet.NewController());
        if (_preparedStylesheet.DefaultInitialTemplateName is { } initialTemplate)
        {
            xt.InitialTemplate = new QName(initialTemplate);
        }
        return xt;
    }

    /// <summary>A transformer for XSLT 3.0's ways of invoking a stylesheet.</summary>
    public Xslt30Transformer Load30() => new(Processor, _preparedStylesheet.NewController());

    /// <summary>The whitespace stripping the stylesheet applies to source documents, for
    /// building them with a <see cref="DocumentBuilder"/>.</summary>
#pragma warning disable IDE1006 // Named as in SaxonCS
    public WhitespacePolicy getWhitespaceStrippingPolicy()
#pragma warning restore IDE1006
    {
        var top = _preparedStylesheet.TopLevelStylesheetPackage!;
        return top.StripsWhitespace ? new WhitespacePolicy(top) : WhitespacePolicy.Unspecified;
    }

    /// <summary>The stylesheet's parameters, by name.</summary>
    public Dictionary<QName, ParameterDetails> GetGlobalParameters()
    {
        var parameters = new Dictionary<QName, ParameterDetails>();
        foreach (var v in _preparedStylesheet.GlobalParameters.Values)
        {
            parameters[new QName(v.VariableQName)] = new ParameterDetails(Processor, v.RequiredType, v.IsRequiredParam, v.Location);
        }
        return parameters;
    }

    /// <summary>
    /// Writes a diagnostic description of the compiled stylesheet, as XML, to the destination.
    /// It isn't the SEF export format and can't be loaded again.
    /// </summary>
    /// <param name="destination">Where the description goes.</param>
    /// <exception cref="SaxonApiException">If writing fails.</exception>
    public void Explain(IDestination destination)
    {
        _ = destination ?? throw new ArgumentNullException(nameof(destination));
        var config = Processor.Implementation;
        try
        {
            var output = destination.GetReceiver(config.MakePipelineConfiguration(), config.ObtainDefaultSerializationProperties());
            _preparedStylesheet.Explain(new Saxon.Trace.ExpressionPresenter(config, output));
        }
        catch (Saxon.Trans.XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>The compiled stylesheet.</summary>
    internal PreparedStylesheet UnderlyingCompiledStylesheet => _preparedStylesheet;
}
