// Ported from net/sf/saxon/trace/XQueryTraceCodeInjector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;

namespace Sagain.Trace;

/// <summary>The code injector for XQuery: traces instructions (constructors), let expressions and attributes.</summary>
internal class XQueryTraceCodeInjector : TraceCodeInjector
{
    /// <inheritdoc/>
    protected override bool IsApplicable(Expression exp) =>
        (exp ?? throw new ArgumentNullException(nameof(exp))).IsInstruction || exp is LetExpression || exp is FixedAttribute;
}
