// Ported from net/sf/saxon/expr/sort/NumericComparer11.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// A <see cref="NumericComparer"/> that converts strings to doubles by the rules of XSD 1.1,
/// where "+INF" is allowed.
/// </summary>
internal sealed class NumericComparer11 : NumericComparer
{
    private NumericComparer11()
        : base(StringToDouble11.Instance)
    {
    }

    /// <summary>The instance (Java <c>getInstance()</c>).</summary>
    public static new NumericComparer11 Instance { get; } = new();

    /// <inheritdoc/>
    public override string Save() => "NC11";
}
