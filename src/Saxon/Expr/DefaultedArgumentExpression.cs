// Ported from net/sf/saxon/expr/DefaultedArgumentExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Expr;

/// <summary>
/// An argument of a function call that wasn't supplied, to be replaced by the parameter's
/// default value.
/// </summary>
internal class DefaultedArgumentExpression : PseudoExpression
{
    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => this;

    /// <inheritdoc/>
    public override string ExpressionName => "defaultValue";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => throw new NotSupportedException();

    /// <summary>An argument whose default is the default collation.</summary>
    public class DefaultCollationArgument : DefaultedArgumentExpression
    {
        /// <inheritdoc/>
        public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
        {
            if (visitor is null)
            {
                throw new ArgumentNullException(nameof(visitor));
            }
            return new StringLiteral(visitor.StaticContext.DefaultCollationName);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => throw new NotSupportedException();
}
