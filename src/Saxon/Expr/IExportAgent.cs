// Ported from net/sf/saxon/expr/ExportAgent.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trace;

namespace Sagain.Expr;

/// <summary>Something that can write itself as an expression tree (Java <c>ExportAgent</c>).</summary>
internal interface IExportAgent
{
    /// <summary>Writes this object's structure to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="Trans.XPathException">The export fails, for example because an expression
    /// won't work in the target environment.</exception>
    void Export(ExpressionPresenter output);
}
