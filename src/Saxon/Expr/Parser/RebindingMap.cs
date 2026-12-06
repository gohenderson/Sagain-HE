// Ported from net/sf/saxon/expr/parser/RebindingMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Parser;

/// <summary>
/// The variables to rebind when an expression is copied: from each binding in the original to
/// the one in the copy (compared by identity).
/// </summary>
public class RebindingMap
{
    private Dictionary<IBinding, IBinding>? _map;

    /// <summary>Records that references to one binding become references to another.</summary>
    /// <param name="oldBinding">The original binding.</param>
    /// <param name="newBinding">The binding in the copy.</param>
    public void Put(IBinding oldBinding, IBinding newBinding)
    {
        _map ??= new Dictionary<IBinding, IBinding>(Z.IdentityComparer<IBinding>.Instance);
        _map[oldBinding] = newBinding;
    }

    /// <summary>The binding in the copy for an original binding, or null.</summary>
    /// <param name="oldBinding">The original binding.</param>
    public IBinding? Get(IBinding oldBinding) =>
        _map is not null && _map.TryGetValue(oldBinding, out var b) ? b : null;
}
