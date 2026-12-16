// Ported from net/sf/saxon/functions/Innermost.java (Saxon-HE 13.1).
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

/// <summary>The function <c>fn:innermost()</c>.</summary>
internal class Innermost : SystemFunction
{
    private bool _presorted;

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset;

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
            if ((arguments[0].SpecialProperties & StaticProperty.OrderedNodeset) != 0)
            {
                _presorted = true;
            }
        }
        return base.MakeOptimizedFunctionCall(visitor, contextInfo, arguments);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return SequenceTool.ToLazySequence(DoInnermost(arguments[0].Iterate()));
    }

    /// <summary>The nodes of a sequence that have no descendants in it, in document order.</summary>
    /// <param name="input">The nodes.</param>
    public ISequenceIterator DoInnermost(ISequenceIterator input)
    {
        if (!_presorted)
        {
            input = new DocumentOrderIterator(input, GlobalOrderComparer.Instance);
        }
        return new InnermostIterator(input);
    }

    private sealed class InnermostIterator : ISequenceIterator
    {
        private readonly ISequenceIterator _in;
        private IGNode? _pending;

        public InnermostIterator(ISequenceIterator input)
        {
            _in = input;
            _pending = (IGNode?)input.Next();
        }

        public IItem? Next()
        {
            if (_pending is null)
            {
                return null;
            }
            while (true)
            {
                var next = (IGNode?)_in.Next();
                if (next is null)
                {
                    var current = _pending;
                    _pending = null;
                    return current;
                }
                if (Navigator.IsAncestorOrSelf(_pending, next))
                {
                    _pending = next;
                }
                else
                {
                    var current = _pending;
                    _pending = next;
                    return current;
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
