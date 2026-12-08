// Ported from net/sf/saxon/expr/flwor/OperandProcessor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Flwor;

/// <summary>Does something with an operand of a clause (Java's functional interface, a delegate here).</summary>
/// <param name="expr">The operand.</param>
public delegate void OperandProcessor(Operand expr);
