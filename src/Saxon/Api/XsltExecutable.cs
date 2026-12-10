// Ported from net/sf/saxon/s9api/XsltExecutable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Value;

namespace Saxon.Api;

/// <summary>
/// A compiled stylesheet, which can be run many times, each run with its own transformer.
/// (Java <c>XsltExecutable</c>.)
/// </summary>
/// <remarks>Saxon-HE has no schemas and can't export stylesheets, and the port has no
/// expression presenter, so there is no <c>getImportedSchema</c>, <c>export</c> or
/// <c>explain</c>.</remarks>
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
    public WhitespacePolicy WhitespaceStrippingPolicy
    {
        get
        {
            var top = _preparedStylesheet.TopLevelStylesheetPackage!;
            return top.StripsWhitespace ? new WhitespacePolicy(top) : WhitespacePolicy.Unspecified;
        }
    }

    /// <summary>The stylesheet's parameters, by name.</summary>
    public Dictionary<QName, ParameterDetails> GlobalParameters
    {
        get
        {
            var parameters = new Dictionary<QName, ParameterDetails>();
            foreach (var v in _preparedStylesheet.GlobalParameters.Values)
            {
                parameters[new QName(v.VariableQName)] = new ParameterDetails(Processor, v.RequiredType, v.IsRequiredParam, v.Location);
            }
            return parameters;
        }
    }

    /// <summary>The compiled stylesheet.</summary>
    public PreparedStylesheet UnderlyingCompiledStylesheet => _preparedStylesheet;
}
