// Ported from net/sf/saxon/expr/PseudoExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>
/// Something that sits in the expression tree while it's being built but is never evaluated,
/// such as an argument left to its default value.
/// </summary>
internal abstract class PseudoExpression : Expression
{
    private void CannotEvaluate() =>
        throw new XPathException("Cannot evaluate pseudo-expression " + GetType().FullName);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => 0;

    /// <inheritdoc/>
    protected sealed override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override IItemType ItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public sealed override IItem? EvaluateItem(IXPathContext context)
    {
        CannotEvaluate();
        return null;
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        CannotEvaluate();
        return false;
    }

    /// <inheritdoc/>
    public sealed override UnicodeString EvaluateAsString(IXPathContext context)
    {
        CannotEvaluate();
        return EmptyUnicodeString.Instance;
    }

    /// <inheritdoc/>
    public sealed override ISequenceIterator Iterate(IXPathContext context)
    {
        CannotEvaluate();
        return null!;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() =>
        throw new NotSupportedException("Cannot evaluate pseudo-expression " + GetType().FullName);
}
