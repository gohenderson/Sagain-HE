// Ported from net/sf/saxon/s9api/XPathExecutable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api.Streams;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Sxpath;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>
/// A compiled XPath expression, which can be loaded and run many times.
/// (Java <c>s9api.XPathExecutable</c>.)
/// </summary>
public class XPathExecutable
{
    private readonly Processor _processor;
    private readonly IndependentContext _env;

    internal XPathExecutable(XPathExpression exp, Processor processor, IndependentContext env)
    {
        UnderlyingExpression = exp;
        _processor = processor;
        _env = env;
    }

    /// <summary>Makes a selector to run the expression once.</summary>
    public XPathSelector Load()
    {
        var declaredVariables = new Dictionary<StructuredQName, XPathVariable>();
        foreach (var v in _env.ExternalVariables)
        {
            declaredVariables[v.VariableQName] = v;
        }
        return new XPathSelector(UnderlyingExpression, declaredVariables);
    }

    /// <summary>The expression as a step: applied to an item, it runs with that item as context.</summary>
    public Step<XdmItem> AsStep() => Step<XdmItem>.Of(item =>
    {
        try
        {
            var selector = Load();
            selector.ContextItem = item;
            return selector.Stream();
        }
        catch (SaxonApiException e)
        {
            throw new SaxonApiUncheckedException(e);
        }
    });

    /// <summary>The static type of the result's items.</summary>
    public XdmItemType ResultItemType =>
        new ConstructedItemType(UnderlyingExpression.InternalExpression.ItemType, _processor.Implementation);

    /// <summary>The static cardinality of the result.</summary>
    public OccurrenceIndicator ResultCardinality =>
        Cardinality.GetOccurrenceIndicatorForCardinality(UnderlyingExpression.InternalExpression.Cardinality);

    /// <summary>The names of the external variables. (Java <c>iterateExternalVariables</c>.)</summary>
    public IEnumerable<QName> ExternalVariables
    {
        get
        {
            var names = new List<QName>();
            foreach (var v in _env.ExternalVariables)
            {
                names.Add(new QName(v.VariableQName));
            }
            return names;
        }
    }

    /// <summary>The required item type of an external variable, or null if there is no such variable.</summary>
    /// <param name="variableName">The variable's name.</param>
    public XdmItemType? GetRequiredItemTypeForVariable(QName variableName)
    {
        if (variableName is null)
        {
            throw new ArgumentNullException(nameof(variableName));
        }
        var v = _env.GetExternalVariable(variableName.StructuredQName);
        return v is null ? null : new ConstructedItemType(v.RequiredType.PrimaryType, _processor.Implementation);
    }

    /// <summary>
    /// The required cardinality of an external variable, as an occurrence indicator
    /// (<see cref="XdmSequenceType.ONE"/>, <see cref="XdmSequenceType.ZERO_OR_ONE"/> and so on);
    /// <see cref="XdmSequenceType.ZERO_OR_MORE"/> if there is no such variable.
    /// </summary>
    /// <param name="variableName">The variable's name.</param>
    public char GetRequiredCardinalityForVariable(QName variableName)
    {
        if (variableName is null)
        {
            throw new ArgumentNullException(nameof(variableName));
        }
        var v = _env.GetExternalVariable(variableName.StructuredQName);
        var occurrence = v is null
            ? OccurrenceIndicator.ZeroOrMore
            : Cardinality.GetOccurrenceIndicatorForCardinality(v.RequiredType.Cardinality);
        return XdmSequenceType.MakeSequenceType(XdmAnyItemType.Instance, occurrence).OccurrenceIndicator;
    }

    /// <summary>The names of the external variables, as <see cref="QName"/>s: <see cref="ExternalVariables"/>.</summary>
    public System.Collections.IEnumerator EnumerateExternalVariables() => ExternalVariables.GetEnumerator();

    /// <summary>The underlying compiled expression.</summary>
    internal XPathExpression UnderlyingExpression { get; }

    /// <summary>The underlying static context.</summary>
    internal IStaticContext UnderlyingStaticContext => _env;
}
