// Ported from net/sf/saxon/expr/elab/SimpleNodePushElaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;

namespace Sagain.Expr.Elab;

/// <summary>
/// The elaborator for instructions that construct nodes with no children: pull and item
/// evaluation make a parentless node (an <see cref="Orphan"/>); subclasses give push evaluation.
/// </summary>
internal abstract class SimpleNodePushElaborator : Elaborator
{
    /// <inheritdoc/>
    public override ISequenceEvaluator Eagerly() => new OptionalItemEvaluator(ElaborateForItem());

    /// <inheritdoc/>
    public override PullEvaluator ElaborateForPull()
    {
        var itemEval = ElaborateForItem();
        return context => SingletonIterator.MakeIterator(itemEval(context));
    }

    /// <inheritdoc/>
    public override PushEvaluator ElaborateForPush() => throw new NotSupportedException();

    /// <inheritdoc/>
    public override ItemEvaluator ElaborateForItem()
    {
        var instr = (SimpleNodeConstructor)Expression;
        var select = instr.Select.MakeElaborator().ElaborateForItem();
        var kind = (short)instr.ItemType.PrimitiveType;
        var config = Configuration;
        return context =>
        {
            var contentItem = select(context);
            UnicodeString content;
            if (contentItem is null)
            {
                content = EmptyUnicodeString.Instance;
            }
            else
            {
                content = instr.CheckContent(contentItem.UnicodeStringValue, context);
            }
            var o = new Orphan(config);
            o.SetNodeKind(kind);
            o.SetStringValue(content);
            o.SetNodeName(instr.EvaluateNodeName(context));
            return o;
        };
    }

    /// <inheritdoc/>
    public override BooleanEvaluator ElaborateForBoolean()
    {
        var ie = ElaborateForItem();
        return context => ExpressionTool.EffectiveBooleanValue(ie(context));
    }

    /// <inheritdoc/>
    public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
    {
        var ie = ElaborateForItem();
        return context =>
        {
            var item = ie(context);
            return item is null ? HandleNullUnicodeString(zeroLengthWhenAbsent) : item.UnicodeStringValue;
        };
    }
}
