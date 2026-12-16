// Ported from net/sf/saxon/expr/flwor/CountClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Expr.Flwor;

/// <summary>A <c>count</c> clause of a FLWOR expression, which numbers the tuples.</summary>
internal class CountClause : Clause
{
    private LocalVariableBinding? _rangeVariable;

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.Count;

    /// <inheritdoc/>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings) =>
        new CountClause { _rangeVariable = RangeVariable.Copy(), PackageData = PackageData, Location = Location };

    /// <summary>The variable.</summary>
    public LocalVariableBinding RangeVariable
    {
        get => _rangeVariable ?? throw new InvalidOperationException("The count clause has no variable");
        set => _rangeVariable = value;
    }

    /// <inheritdoc/>
    public override LocalVariableBinding[] RangeVariables => [RangeVariable];

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context) => new CountClausePull(source, this);

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context) =>
        new CountClausePush(output, destination, this);

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor)
    {
    }

    /// <inheritdoc/>
    public override string ToString() => "count $" + RangeVariable.VariableQName.DisplayName;

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement("count");
        output.EmitAttribute("var", RangeVariable.VariableQName);
        output.EndElement();
    }
}
