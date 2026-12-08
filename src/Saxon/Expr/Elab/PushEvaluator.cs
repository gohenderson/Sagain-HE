// Ported from net/sf/saxon/expr/elab/PushEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;

namespace Saxon.Expr.Elab;

/// <summary>
/// Evaluates an expression by writing its result to an outputter (Java's functional interface,
/// a delegate here). Tail calls aren't ported, so it returns nothing where the Java returns a
/// <c>TailCall</c>.
/// </summary>
/// <param name="output">Where to write the result.</param>
/// <param name="context">The dynamic context.</param>
/// <exception cref="Trans.XPathException">A dynamic error.</exception>
public delegate void PushEvaluator(IOutputter output, IXPathContext context);
