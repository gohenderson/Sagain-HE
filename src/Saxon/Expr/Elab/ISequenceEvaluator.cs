// Ported from net/sf/saxon/expr/elab/SequenceEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Expr.Elab;

/// <summary>
/// Evaluates an expression as a sequence, eagerly or lazily (Java <c>SequenceEvaluator</c>).
/// A grounded result can safely be cast to <see cref="IGroundedValue"/>.
/// </summary>
public interface ISequenceEvaluator
{
    /// <summary>Evaluates the expression.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    ISequence Evaluate(IXPathContext context);
}
