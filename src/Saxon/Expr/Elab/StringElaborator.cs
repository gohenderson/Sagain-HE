// Ported from net/sf/saxon/expr/elab/StringElaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Tree.Iter;
using Saxon.Value;

namespace Saxon.Expr.Elab;

/// <summary>An elaborator for expressions that return a string: the other ways are derived from string evaluation.</summary>
public abstract class StringElaborator : Elaborator
{
    /// <summary>Whether an empty result is returned as a zero-length string (false, unless overridden).</summary>
    public virtual bool ReturnZeroLengthWhenAbsent => false;

    /// <inheritdoc/>
    public override PullEvaluator ElaborateForPull()
    {
        var strEval = ElaborateForUnicodeString(ReturnZeroLengthWhenAbsent);
        return context =>
        {
            var value = strEval(context);
            return value is null
                ? EmptyIterator.Instance
                : SingletonIterator.MakeIterator(StringValue.MakeUStringValue(value));
        };
    }

    /// <inheritdoc/>
    public override ItemEvaluator ElaborateForItem()
    {
        var strEval = ElaborateForUnicodeString(ReturnZeroLengthWhenAbsent);
        return context =>
        {
            var value = strEval(context);
            return value is null ? null : StringValue.MakeUStringValue(value);
        };
    }

    /// <inheritdoc/>
    public override BooleanEvaluator ElaborateForBoolean()
    {
        var strEval = ElaborateForUnicodeString(ReturnZeroLengthWhenAbsent);
        return context =>
        {
            var value = strEval(context);
            return value is not null && !value.IsEmpty;
        };
    }

    /// <inheritdoc/>
    public abstract override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent);
}
