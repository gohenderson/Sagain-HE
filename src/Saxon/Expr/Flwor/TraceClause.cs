// Ported from net/sf/saxon/expr/flwor/TraceClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;

namespace Sagain.Expr.Flwor;

/// <summary>
/// A clause put after each clause of a FLWOR expression compiled for tracing: it tells the trace
/// listener as each tuple goes through the clause before it.
/// </summary>
/// <remarks>The port's FLWOR expressions have no push streams, so there is no <c>TraceClausePush</c>.</remarks>
internal class TraceClause : Clause
{
    private readonly Clause _target;
    private readonly FlworExpression _flworExpression;

    /// <summary>A trace clause for a clause.</summary>
    /// <param name="expression">The FLWOR expression.</param>
    /// <param name="target">The clause traced.</param>
    public TraceClause(FlworExpression expression, Clause target)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _flworExpression = expression ?? throw new ArgumentNullException(nameof(expression));
    }

    /// <summary>The namespaces in scope, for the trace.</summary>
    public INamespaceResolver? NamespaceResolver => _flworExpression.RetainedStaticContext;

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.Trace;

    /// <inheritdoc/>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings) => new TraceClause(flwor, _target);

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context) =>
        new TraceClausePull(source, this, _target);

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context) =>
        new TraceClausePush(output, destination, this, _target);

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor)
    {
    }

    /// <inheritdoc/>
    public override string ToString() => "trace";

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement("trace");
        output.EndElement();
    }
}
