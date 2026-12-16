// Ported from net/sf/saxon/expr/ItemTypeCheckingFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>
/// Checks that each item of a sequence is an instance of a required item type, raising the
/// error its role gives when one isn't.
/// </summary>
/// <param name="requiredItemType">The required item type.</param>
/// <param name="roleSupplier">Gives the role, for the error message and code.</param>
/// <param name="location">Where the check is in the query.</param>
/// <param name="config">The configuration.</param>
internal sealed class ItemTypeCheckingFunction(IItemType requiredItemType, Func<RoleDiagnostic> roleSupplier, ILocation? location, Configuration config)
{
    /// <summary>Checks one item, giving it back unchanged.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The item.</returns>
    /// <exception cref="XPathException">The item isn't of the required type.</exception>
    public IItem MapItem(IItem item)
    {
        if (!requiredItemType.Matches(item))
        {
            var role = roleSupplier();
            var message = role.ComposeErrorMessage(requiredItemType, item, config.TypeHierarchy);
            var errorCode = role.ErrorCode;
            throw new XPathException(message, errorCode, location).AsTypeErrorIf(errorCode != "XPDY0050");
        }
        return item;
    }
}
