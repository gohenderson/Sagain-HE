// Ported from net/sf/saxon/expr/DraftExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// An expression the parser makes before it can know what the expression is, which
/// <c>simplify</c> replaces: in XQuery, a function call or reference, which may come before
/// the function is declared.
/// </summary>
internal abstract class DraftExpression : Expression
{
    /// <inheritdoc/>
    public override IItemType ItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public override SequenceType StaticType => SequenceType.AnySequence;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Any;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => 0;
}
