// Ported from net/sf/saxon/functions/Outermost.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>The function <c>fn:outermost()</c>.</summary>
internal class Outermost : SystemFunction
{
    private bool _presorted;

    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (!arguments[0].ItemType.UType.Overlaps(UType.JNode))
        {
            if ((arguments[0].SpecialProperties & StaticProperty.PeerNodeset) != 0)
            {
                return arguments[0];
            }
        }
        _presorted = (arguments[0].SpecialProperties & StaticProperty.OrderedNodeset) != 0;
        return null;
    }

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var input = arguments[0].Iterate();
        if (!_presorted)
        {
            input = new DocumentOrderIterator(input, GlobalOrderComparer.Instance);
        }
        return SequenceTool.ToLazySequence(new OutermostIterator(input));
    }

    private sealed class OutermostIterator : ISequenceIterator
    {
        private readonly ISequenceIterator _in;
        private IGNode? _current;

        public OutermostIterator(ISequenceIterator input)
        {
            _in = input;
        }

        public IItem? Next()
        {
            while (true)
            {
                var next = (IGNode?)_in.Next();
                if (next is null)
                {
                    _current = null;
                    return null;
                }
                if (_current is null || !Navigator.IsAncestorOrSelf(_current, next))
                {
                    _current = next;
                    return _current;
                }
            }
        }

        public void Dispose() => _in.Dispose();
    }

    /// <inheritdoc/>
    public override void ExportAttributes(ExpressionPresenter output)
    {
        base.ExportAttributes(output);
        if (_presorted)
        {
            output.EmitAttribute("flags", "p");
        }
    }

    /// <inheritdoc/>
    public override void ImportAttributes(IReadOnlyDictionary<string, string> attributes)
    {
        base.ImportAttributes(attributes);
        if (attributes is not null && attributes.TryGetValue("flags", out var flags) && flags.IndexOf('p') >= 0)
        {
            _presorted = true;
        }
    }
}
