// Ported from net/sf/saxon/expr/flwor/ClauseInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Om;
using Sagain.Trace;

namespace Sagain.Expr.Flwor;

/// <summary>A FLWOR clause as the trace listener sees it.</summary>
/// <param name="clause">The clause.</param>
internal class ClauseInfo(Clause clause) : ITraceable
{
    /// <summary>The clause.</summary>
    public Clause Clause { get; } = clause ?? throw new ArgumentNullException(nameof(clause));

    /// <inheritdoc/>
    public ILocation Location => Clause.Location;

    /// <summary>The name of the clause's first variable, or null if it has none.</summary>
    public StructuredQName? ObjectName
    {
        get
        {
            var vars = Clause.RangeVariables;
            return vars.Length > 0 ? vars[0].VariableQName : null;
        }
    }

    /// <summary>The namespaces in scope.</summary>
    public INamespaceResolver? NamespaceResolver { get; set; }

    /// <summary>The URI of the clause's module.</summary>
    public string? SystemId => Clause.Location.SystemId;

    /// <summary>The clause's line number.</summary>
    public int LineNumber => Clause.Location.LineNumber;

#pragma warning disable CA1822 // Instance members, as in the Java
    /// <summary>Always null.</summary>
    public string? PublicId => null;

    /// <summary>Always -1.</summary>
    public int ColumnNumber => -1;
#pragma warning restore CA1822

    /// <summary>Has no properties to give.</summary>
    /// <param name="consumer">What takes them.</param>
    public void GatherProperties(Action<string, object?> consumer)
    {
    }
}
