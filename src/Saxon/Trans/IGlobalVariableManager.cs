// Ported from net/sf/saxon/trans/GlobalVariableManager.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;

namespace Sagain.Trans;

/// <summary>Something that holds global variables, to which the optimizer can add new ones (for loop-lifted expressions).</summary>
internal interface IGlobalVariableManager
{
    /// <summary>A global variable whose select expression is the same as an expression, or null.</summary>
    /// <param name="selectExpression">The expression.</param>
    GlobalVariable? GetEquivalentVariable(Expression selectExpression);

    /// <summary>Adds a global variable.</summary>
    /// <param name="variable">The variable.</param>
    /// <exception cref="XPathException">It can't be added.</exception>
    void AddGlobalVariable(GlobalVariable variable);
}
