// Ported from net/sf/saxon/expr/elab/PushEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Instruct;

namespace Sagain.Expr.Elab;

/// <summary>
/// Evaluates an expression by writing its result to an outputter (Java's functional interface,
/// a delegate here).
/// </summary>
/// <param name="output">Where to write the result.</param>
/// <param name="context">The dynamic context.</param>
/// <returns>
/// Null, or a <see cref="ITailCall"/>: work the caller must finish, either by processing tail
/// calls until one returns null (<see cref="Expression.DispatchTailCall"/>) or by returning it to
/// its own caller.
/// </returns>
/// <exception cref="Trans.XPathException">A dynamic error.</exception>
internal delegate ITailCall? PushEvaluator(IOutputter output, IXPathContext context);
