// Ported from net/sf/saxon/expr/Negatable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Type;

namespace Sagain.Expr;

/// <summary>An expression that can be negated, giving the opposite boolean result (Java <c>Negatable</c>).</summary>
internal interface INegatable
{
    /// <summary>Whether the expression can be negated (a comparison that might involve NaN can't).</summary>
    /// <param name="th">The type hierarchy.</param>
    bool IsNegatable(TypeHierarchy th);

    /// <summary>The negated expression.</summary>
    Expression Negate();
}
