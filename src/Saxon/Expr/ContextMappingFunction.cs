// Ported from net/sf/saxon/expr/ContextMappingFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr;

/// <summary>
/// Maps the context item (held in the dynamic context) to a sequence, for
/// <see cref="ContextMappingIterator"/>. (A Java functional interface; a delegate here.)
/// </summary>
/// <param name="context">The dynamic context, whose context item is the item to map.</param>
internal delegate ISequenceIterator ContextMappingFunction(IXPathContext context);
