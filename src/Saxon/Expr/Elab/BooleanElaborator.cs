// Ported from net/sf/saxon/expr/elab/BooleanElaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr.Elab;

/// <summary>An elaborator for expressions that return a boolean: the other ways are derived from boolean evaluation.</summary>
internal abstract class BooleanElaborator : Elaborator
{
    /// <inheritdoc/>
    public override PullEvaluator ElaborateForPull()
    {
        var b = ElaborateForBoolean();
        return context => SingletonIterator.MakeIterator(BooleanValue.Get(b(context)));
    }

    /// <inheritdoc/>
    public override ItemEvaluator ElaborateForItem()
    {
        var b = ElaborateForBoolean();
        return context => BooleanValue.Get(b(context));
    }

    /// <inheritdoc/>
    public abstract override BooleanEvaluator ElaborateForBoolean();

    /// <inheritdoc/>
    public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
    {
        var b = ElaborateForBoolean();
        return context => b(context) ? StringConstants.True : StringConstants.False;
    }
}
