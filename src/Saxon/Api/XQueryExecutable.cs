// Ported from net/sf/saxon/s9api/XQueryExecutable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Query;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>
/// A compiled query, which can be run any number of times, in any number of threads, through
/// the evaluators it loads. (Java <c>s9api.XQueryExecutable</c>.)
/// </summary>
public class XQueryExecutable
{
    private readonly Processor _processor;

    internal XQueryExecutable(Processor processor, XQueryExpression exp)
    {
        _processor = processor;
        UnderlyingCompiledQuery = exp;
    }

    /// <summary>Makes an evaluator, to run the query once.</summary>
    /// <returns>The evaluator.</returns>
    public XQueryEvaluator Load() => new(_processor, UnderlyingCompiledQuery);

    /// <summary>The static type of the result's items.</summary>
    public XdmItemType ResultItemType =>
        new ConstructedItemType(UnderlyingCompiledQuery.Expression.ItemType, _processor.Implementation);

    /// <summary>The static cardinality of the result.</summary>
    public OccurrenceIndicator ResultCardinality =>
        Cardinality.GetOccurrenceIndicatorForCardinality(UnderlyingCompiledQuery.Expression.Cardinality);

    /// <summary>Whether the query is an updating query: always false, since XQuery Update
    /// needs Saxon-EE.</summary>
#pragma warning disable CA1822 // An instance member, as in the Java
    public bool IsUpdateQuery => XQueryExpression.IsUpdateQuery;
#pragma warning restore CA1822

    /// <summary>
    /// Writes a diagnostic description of the compiled query, as XML, to the destination.
    /// </summary>
    /// <param name="destination">Where the description goes.</param>
    /// <exception cref="SaxonApiException">If writing fails.</exception>
    public void Explain(IDestination destination)
    {
        _ = destination ?? throw new ArgumentNullException(nameof(destination));
        var config = _processor.Implementation;
        try
        {
            var pipe = config.MakePipelineConfiguration();
            UnderlyingCompiledQuery.Explain(new Sagain.Trace.ExpressionPresenter(config, destination.GetReceiver(pipe, config.ObtainDefaultSerializationProperties())));
        }
        catch (Sagain.Trans.XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>The compiled query.</summary>
    internal XQueryExpression UnderlyingCompiledQuery { get; }

    /// <summary>The processor that compiled the query.</summary>
    public Processor Processor => _processor;

    /// <summary>
    /// The query's external variables (<c>declare variable ... external</c>), by name, with
    /// their declared types and whether a value must be supplied.
    /// </summary>
    public IDictionary<QName, ParameterDetails> GetExternalVariables()
    {
        var variables = new Dictionary<QName, ParameterDetails>();
        // The executable registers only the required parameters, so the module's are read.
        foreach (var variable in UnderlyingCompiledQuery.MainModule.AllGlobalVariables)
        {
            if (variable is not Sagain.Expr.Instruct.GlobalParam v)
            {
                continue;
            }
            variables[new QName(v.VariableQName)] = new ParameterDetails(_processor, v.RequiredType, v.IsRequiredParam, v.Location);
        }
        return variables;
    }
}
