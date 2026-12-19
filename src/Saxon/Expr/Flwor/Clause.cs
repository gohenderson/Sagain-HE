// Ported from net/sf/saxon/expr/flwor/Clause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Expr.Flwor;

/// <summary>A clause of a FLWOR expression: <c>for</c>, <c>let</c>, <c>where</c>, <c>order by</c> and so on.</summary>
internal abstract class Clause
{
    /// <summary>The kinds of clause.</summary>
    public enum ClauseName
    {
        /// <summary>A <c>for</c> clause.</summary>
        For,

        /// <summary>A <c>let</c> clause.</summary>
        Let,

        /// <summary>A window clause.</summary>
        Window,

        /// <summary>A <c>group by</c> clause.</summary>
        GroupBy,

        /// <summary>A <c>count</c> clause.</summary>
        Count,

        /// <summary>An <c>order by</c> clause.</summary>
        OrderBy,

        /// <summary>A <c>where</c> clause.</summary>
        Where,

        /// <summary>A trace clause (Saxon's).</summary>
        Trace,

        /// <summary>A diagnostic clause (Saxon's).</summary>
        Diag,

        /// <summary>A <c>for member</c> clause (XQuery 4.0).</summary>
        ForMember,
    }

    private ILocation? _location;

    /// <summary>Where the clause is in the query.</summary>
    public ILocation Location
    {
        get => _location ?? Loc.None;
        set => _location = value;
    }

    /// <summary>The package the clause is in.</summary>
    public PackageData? PackageData { get; set; }

    /// <summary>The configuration.</summary>
    public Configuration Configuration =>
        (PackageData ?? throw new InvalidOperationException("The clause has no package")).Configuration;

    /// <summary>Whether the clause is evaluated repeatedly, because a looping clause comes before it.</summary>
    public virtual bool IsRepeated { get; set; }

    /// <summary>A copy of the clause, for a copy of the FLWOR expression.</summary>
    /// <param name="flwor">The new FLWOR expression.</param>
    /// <param name="rebindings">The variables rebound so far.</param>
    public abstract Clause Copy(FlworExpression flwor, RebindingMap rebindings);

    /// <summary>Optimizes the clause (its operands are optimized separately).</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">The static context item type.</param>
    public virtual void Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
    }

    /// <summary>Type-checks the clause (its operands are type-checked separately).</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">The static context item type.</param>
    public virtual void TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
    }

    /// <summary>The tuple stream this clause makes from the stream of the clauses before it.</summary>
    /// <param name="source">The stream of the clauses before it.</param>
    /// <param name="context">The dynamic context.</param>
    public abstract TuplePull GetPullStream(TuplePull source, IXPathContext context);

    /// <summary>
    /// The push-mode tuple stream for this clause, which passes the tuples it makes to the stream
    /// of the clause after it.
    /// </summary>
    /// <param name="destination">The stream of the clause after it.</param>
    /// <param name="output">The destination of the FLWOR expression's result.</param>
    /// <param name="context">The dynamic context.</param>
    public abstract TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context);

    /// <summary>Applies a processor to each of the clause's operands.</summary>
    /// <param name="processor">The processor.</param>
    public abstract void ProcessOperands(OperandProcessor processor);

    /// <summary>The variables the clause binds.</summary>
    public virtual LocalVariableBinding[] RangeVariables => [];

    /// <summary>What a trace listener is told about the clause: the name of its first variable, if any.</summary>
    public virtual IDictionary<string, object?> GetTraceInfo()
    {
        var vars = RangeVariables;
        if (vars.Length == 0)
        {
            return new Dictionary<string, object?>();
        }
        return new Dictionary<string, object?>(1) { ["var"] = "$" + vars[0].VariableQName.DisplayName };
    }

    /// <summary>Adds the references to a variable within the clause to a list.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="binding">The variable.</param>
    /// <param name="refs">The list.</param>
    public virtual void GatherVariableReferences(ExpressionVisitor visitor, IBinding binding, IList<VariableReference> refs)
    {
    }

    /// <summary>Whether the clause has a reference to the variable that stops it being inlined.</summary>
    /// <param name="binding">The variable.</param>
    public virtual bool ContainsNonInlineableVariableReference(IBinding binding) => false;

    /// <summary>Gives the references to a variable bound by this clause the static type of its value.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="references">The references.</param>
    /// <param name="returnExpr">The FLWOR expression's return clause.</param>
    public virtual void RefineVariableType(ExpressionVisitor visitor, IList<VariableReference> references, Expression returnExpr)
    {
    }

    /// <summary>The kind of clause.</summary>
    public abstract ClauseName ClauseKey { get; }

    /// <summary>A short description of the clause, for diagnostics.</summary>
    public virtual string ToShortString() => ToString() ?? "";

    /// <summary>The lower-case name of a kind of clause, as the Java's <c>toString().toLowerCase()</c> gives it.</summary>
    /// <param name="name">The kind of clause.</param>
    public static string KeyName(ClauseName name) => name switch
    {
        ClauseName.For => "for",
        ClauseName.Let => "let",
        ClauseName.Window => "window",
        ClauseName.GroupBy => "group_by",
        ClauseName.Count => "count",
        ClauseName.OrderBy => "order_by",
        ClauseName.Where => "where",
        ClauseName.Trace => "trace",
        ClauseName.Diag => "diag",
        _ => "for_member",
    };

    /// <summary>Writes the clause to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="Trans.XPathException">The export fails.</exception>
    public abstract void Explain(ExpressionPresenter output);
}
