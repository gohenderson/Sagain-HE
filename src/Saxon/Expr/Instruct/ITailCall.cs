// Ported from net/sf/saxon/expr/instruct/TailCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Instruct;

/// <summary>
/// A call that hasn't been made yet: a template call in a tail position
/// (<c>xsl:apply-templates</c>, <c>xsl:call-template</c> or <c>xsl:next-match</c>), returned
/// by a push evaluator (<see cref="Elab.PushEvaluator"/>) so that the caller makes it from lower
/// down the stack. A chain of recursive calls so becomes a loop.
/// </summary>
public interface ITailCall
{
    /// <summary>
    /// Makes the call. It may return another tail call, which must be processed too: that is
    /// how nested recursive calls become iteration.
    /// </summary>
    /// <returns>A further tail call, if the recursion continues; null if it has finished.</returns>
    /// <exception cref="Trans.XPathException">A dynamic error in the call.</exception>
    ITailCall? ProcessLeavingTail();
}
