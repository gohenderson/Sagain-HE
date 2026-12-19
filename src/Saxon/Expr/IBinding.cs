// Ported from net/sf/saxon/expr/Binding.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Something a variable reference refers to: a range variable (<c>for</c>, <c>let</c>,
/// <c>some</c>, <c>every</c>), a global variable, a parameter, and so on.
/// </summary>
internal interface IBinding
{
    /// <summary>The variable's declared type.</summary>
    SequenceType RequiredType { get; }

    /// <summary>The variable's value in a dynamic context.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">A dynamic error evaluating it.</exception>
    ISequence EvaluateVariable(IXPathContext context);

    /// <summary>Whether the variable is global.</summary>
    bool IsGlobal { get; }

    /// <summary>Whether the variable can be assigned to (Saxon's <c>saxon:assign</c>).</summary>
    bool IsAssignable { get; }

    /// <summary>The variable's name.</summary>
    StructuredQName VariableQName { get; }

    /// <summary>Records a reference to the variable.</summary>
    /// <param name="reference">The reference.</param>
    /// <param name="isLoopingReference">Whether the reference is in a loop (so it may be evaluated more than once).</param>
    void AddReference(VariableReference reference, bool isLoopingReference);
}
