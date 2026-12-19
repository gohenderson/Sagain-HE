// Ported from net/sf/saxon/expr/parser/CodeInjector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Flwor;
using Sagain.Trace;

namespace Sagain.Expr.Parser;

/// <summary>
/// Adds code to expressions as they are compiled: the trace code injectors wrap them in
/// <see cref="Instruct.TraceExpression"/>s and components' bodies in
/// <see cref="Instruct.ComponentTracer"/>s.
/// </summary>
/// <remarks>
/// .NET Framework has no default interface methods, so each injector implements every member
/// (the Java's defaults change nothing).
/// </remarks>
internal interface ICodeInjector
{
    /// <summary>Wraps an expression (or not).</summary>
    /// <param name="exp">The expression.</param>
    /// <returns>The expression to use in its place.</returns>
    Expression Inject(Expression exp);

    /// <summary>Wraps a component's body (or not).</summary>
    /// <param name="component">The component.</param>
    void Process(ITraceableComponent component);

    /// <summary>Wraps a FLWOR clause (or not).</summary>
    /// <param name="expression">The FLWOR expression.</param>
    /// <param name="clause">The clause.</param>
    /// <returns>The clause to use in its place.</returns>
    Clause InjectClause(FlworExpression expression, Clause clause);
}
