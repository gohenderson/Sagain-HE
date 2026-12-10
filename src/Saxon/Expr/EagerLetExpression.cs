// Ported from net/sf/saxon/expr/EagerLetExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Expr.Parser;

namespace Saxon.Expr;

/// <summary>
/// A let expression whose variable is always evaluated eagerly, used in queries compiled for
/// tracing so that the variable's evaluation shows where it's declared.
/// </summary>
public class EagerLetExpression : LetExpression
{
    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var e = base.Optimize(visitor, contextInfo);
        if (ReferenceEquals(e, this))
        {
            SetEvaluator(Sequence.MakeElaborator().Eagerly());
        }
        return e;
    }
}
