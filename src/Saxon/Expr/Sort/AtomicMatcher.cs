// Ported from net/sf/saxon/expr/sort/AtomicMatcher.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>Tests whether two atomic values match (Java's functional interface, a delegate here).</summary>
/// <param name="av0">The first value.</param>
/// <param name="av2">The second value.</param>
internal delegate bool AtomicMatcher(AtomicValue av0, AtomicValue av2);
