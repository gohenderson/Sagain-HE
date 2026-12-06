// Ported from net/sf/saxon/expr/ContextSwitchingExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr;

/// <summary>
/// An expression that evaluates its action once for each item its select expression delivers,
/// with that item as the context, such as <c>/</c> and filters.
/// </summary>
public interface IContextSwitchingExpression : IContextOriginator
{
    /// <summary>The expression that supplies the context items.</summary>
    Expression SelectExpression { get; }

    /// <summary>The expression evaluated for each context item.</summary>
    Expression ActionExpression { get; }
}
