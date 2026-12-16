// Ported from net/sf/saxon/s9api/XPathSelector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Collections;
using Sagain.Api.Streams;
using Saxon;
using Saxon.Om;
using Saxon.Sxpath;
using Saxon.Trans;

namespace Sagain.Api;

/// <summary>
/// One run of a compiled XPath expression: set the context item and variables, then evaluate.
/// (Java <c>s9api.XPathSelector</c>.)
/// </summary>
public class XPathSelector : IEnumerable<XdmItem>
{
    private readonly XPathExpression _exp;
    private readonly XPathDynamicContext _dynamicContext;
    private readonly Dictionary<StructuredQName, XPathVariable> _declaredVariables;

    internal XPathSelector(XPathExpression exp, Dictionary<StructuredQName, XPathVariable> declaredVariables)
    {
        _exp = exp;
        _declaredVariables = declaredVariables;
        _dynamicContext = exp.CreateDynamicContext();
    }

    /// <summary>The context item, or null if not set.</summary>
    /// <exception cref="SaxonApiException">On set: the item is a schema-validated node, or
    /// doesn't match the required context item type.</exception>
    public XdmItem? ContextItem
    {
        get => XdmItem.WrapItem(_dynamicContext.ContextItem);
        set
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            if (!_exp.InternalExpression.PackageData.IsSchemaAware)
            {
                var it = value.UnderlyingValue.Head();
                if (it is INodeInfo node && node.TreeInfo.IsTyped)
                {
                    throw new SaxonApiException(
                        "The supplied node has been schema-validated, but the XPath expression was compiled without schema-awareness");
                }
            }
            try
            {
                _dynamicContext.SetContextItem(value.UnderlyingValue);
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
    }

    /// <summary>Sets the value of an external variable.</summary>
    /// <param name="name">The variable's name.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="SaxonApiException">The variable isn't declared, or the value doesn't
    /// match its type.</exception>
    public void SetVariable(QName name, XdmValue value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (!_declaredVariables.TryGetValue(name.StructuredQName, out var v))
        {
            throw new SaxonApiException(new XPathException("Variable has not been declared: " + name));
        }
        try
        {
            _dynamicContext.SetVariable(v, value.UnderlyingValue);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>
    /// The resource resolver for the documents the expression reads (with <c>doc()</c> and its
    /// relatives), asked before the configuration's; null (the default) for the
    /// configuration's alone.
    /// </summary>
    internal Saxon.Lib.IResourceResolver? ResourceResolver
    {
        get => _dynamicContext.ResourceResolver;
        set => _dynamicContext.ResourceResolver = value;
    }

    /// <summary>
    /// The resource resolver for the documents the expression reads, as a
    /// <see cref="Api.ResourceResolver"/>: SaxonCS's shape of <see cref="ResourceResolver"/>.
    /// </summary>
    public ResourceResolver? XmlDocumentResolver
    {
        get => ResourceResolverWrapper.Unwrap(ResourceResolver,
            Controller.Configuration.Processor as Processor ?? new Processor(Controller.Configuration));
        set => ResourceResolver = ResourceResolverWrapper.Wrap(value);
    }

    /// <summary>
    /// The resource resolver for <c>unparsed-text()</c> and its relatives, asked before the
    /// <see cref="UnparsedTextUriResolver"/>; null (the default) for that alone.
    /// </summary>
    public ResourceResolver? TextResolver
    {
        get => (UnparsedTextUriResolver as TextResolverWrapper)?.Resolver;
        set
        {
            var fallback = (UnparsedTextUriResolver as TextResolverWrapper)?.Fallback ?? UnparsedTextUriResolver;
            UnparsedTextUriResolver = value is null ? fallback : new TextResolverWrapper(value, fallback);
        }
    }

    /// <summary>What reads the text for <c>unparsed-text()</c> and its relatives (Java <c>getUnparsedTextURIResolver</c>, <c>setUnparsedTextResolver</c>).</summary>
    internal Saxon.Lib.IUnparsedTextUriResolver UnparsedTextUriResolver
    {
        get => Controller.UnparsedTextUriResolver;
        set => Controller.UnparsedTextUriResolver = value;
    }

    /// <summary>Where warnings and recoverable errors are reported.</summary>
    public ErrorReporter ErrorReporter
    {
        get => ErrorReporterWrapper.Unwrap(UnderlyingErrorReporter)!;
        set => UnderlyingErrorReporter = ErrorReporterWrapper.Wrap(value ?? throw new ArgumentNullException(nameof(value)))!;
    }

    /// <summary>The engine's error reporter that <see cref="ErrorReporter"/> sets.</summary>
    internal Saxon.Lib.IErrorReporter UnderlyingErrorReporter
    {
        get => Controller.ErrorReporter;
        set => Controller.ErrorReporter = value;
    }

    /// <summary>Where <c>fn:trace</c> writes, or null to write nothing.</summary>
    public Saxon.Lib.Logger? TraceFunctionDestination
    {
        get => Controller.TraceFunctionDestination;
        set => Controller.TraceFunctionDestination = value;
    }

    private Controller Controller => _dynamicContext.XPathContextObject.Controller!;

    /// <summary>Evaluates the expression.</summary>
    /// <returns>The result.</returns>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public XdmValue Evaluate()
    {
        try
        {
            return XdmValue.Wrap(SequenceTool.ToGroundedValue(_exp.Iterate(_dynamicContext)));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Evaluates the expression, returning its first item or null.</summary>
    /// <returns>The first item, or null if the result is empty.</returns>
    /// <exception cref="SaxonApiException">A dynamic error.</exception>
    public XdmItem? EvaluateSingle()
    {
        try
        {
            var i = _exp.EvaluateSingle(_dynamicContext);
            return i is null ? null : (XdmItem)XdmValue.Wrap(i);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Evaluates the expression lazily.</summary>
    /// <exception cref="SaxonApiUncheckedException">A dynamic error.</exception>
    public XdmSequenceIterator<XdmItem> GetEnumerator()
    {
        try
        {
            return new XdmSequenceIterator<XdmItem>(_exp.Iterate(_dynamicContext));
        }
        catch (XPathException e)
        {
            throw new SaxonApiUncheckedException(e);
        }
    }

    IEnumerator<XdmItem> IEnumerable<XdmItem>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Evaluates the expression lazily, as a stream.</summary>
    /// <exception cref="SaxonApiUncheckedException">A dynamic error.</exception>
    public XdmStream<XdmItem> Stream() => new(Drain(GetEnumerator()));

    private static IEnumerable<XdmItem> Drain(XdmSequenceIterator<XdmItem> iterator)
    {
        using (iterator)
        {
            while (iterator.MoveNext())
            {
                yield return iterator.Current;
            }
        }
    }

    /// <summary>The effective boolean value of the result.</summary>
    /// <exception cref="SaxonApiException">A dynamic error, or no effective boolean value.</exception>
    public bool EffectiveBooleanValue()
    {
        try
        {
            return _exp.EffectiveBooleanValue(_dynamicContext);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>The underlying dynamic context.</summary>
    internal XPathDynamicContext UnderlyingXPathContext => _dynamicContext;

    /// <summary>The underlying dynamic context: <see cref="UnderlyingXPathContext"/>.</summary>
    internal XPathDynamicContext Implementation => _dynamicContext;
}
