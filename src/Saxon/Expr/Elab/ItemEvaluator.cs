// Ported from net/sf/saxon/expr/elab/ItemEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr.Elab;

/// <summary>Evaluates an expression as one item, or null for an empty sequence (Java's functional interface, a delegate here).</summary>
/// <param name="context">The dynamic context.</param>
/// <exception cref="Trans.XPathException">A dynamic error.</exception>
internal delegate IItem? ItemEvaluator(IXPathContext context);
