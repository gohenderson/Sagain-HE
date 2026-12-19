// Ported from net/sf/saxon/expr/ItemMappingFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr;

/// <summary>
/// Maps one item to one item, or null to drop it: the function an <see cref="ItemMappingIterator"/>
/// applies (Java's functional interface, a delegate here).
/// </summary>
/// <param name="item">The item.</param>
internal delegate IItem? ItemMappingFunction(IItem item);
