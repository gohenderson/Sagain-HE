// Ported from net/sf/saxon/functions/InsertBefore.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>The function <c>fn:insert-before()</c>.</summary>
internal class InsertBefore : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var n = (Value.NumericValue)arguments[1].Head()!;
        var pos = unchecked((int)n.ToLong());
        return SequenceTool.ToLazySequence(new InsertIterator(arguments[0].Iterate(), arguments[2].Iterate(), pos));
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        var call = new InsertBeforeCall(this, arguments);
        call.SetRetainedStaticContext(LocalRetainedStaticContext);
        return call;
    }

    /// <summary>A call, whose item type is the common supertype of the two sequences'. (An anonymous class in the Java.)</summary>
    private sealed class InsertBeforeCall : SystemFunctionCall
    {
        public InsertBeforeCall(InsertBefore fn, Expression[] arguments)
            : base(fn, arguments)
        {
        }

        public override IItemType ItemType => SaxonType.GetCommonSuperType(GetArg(0).ItemType, GetArg(2).ItemType);
    }

    /// <summary>An iterator over a sequence with another inserted before a position.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: InsertBefore.InsertIterator.")]
    public class InsertIterator : ISequenceIterator
    {
        private readonly ISequenceIterator _base;
        private readonly ISequenceIterator _insert;
        private readonly int _insertPosition;
        private int _position;
        private bool _inserting;

        /// <summary>Creates the iterator.</summary>
        /// <param name="base">The sequence.</param>
        /// <param name="insert">The items to insert.</param>
        /// <param name="insertPosition">The position (from 1) to insert them before.</param>
        public InsertIterator(ISequenceIterator @base, ISequenceIterator insert, int insertPosition)
        {
            _base = @base ?? throw new ArgumentNullException(nameof(@base));
            _insert = insert ?? throw new ArgumentNullException(nameof(insert));
            _insertPosition = Math.Max(insertPosition, 1);
            _inserting = insertPosition == 1;
        }

        /// <inheritdoc/>
        public IItem? Next()
        {
            IItem? nextItem;
            if (_inserting)
            {
                nextItem = _insert.Next();
                if (nextItem is null)
                {
                    _inserting = false;
                    nextItem = _base.Next();
                }
            }
            else if (_position == _insertPosition - 1)
            {
                nextItem = _insert.Next();
                if (nextItem is null)
                {
                    nextItem = _base.Next();
                }
                else
                {
                    _inserting = true;
                }
            }
            else
            {
                nextItem = _base.Next();
                if (nextItem is null && _position < _insertPosition - 1)
                {
                    _inserting = true;
                    nextItem = _insert.Next();
                }
            }
            if (nextItem is null)
            {
                _position = -1;
                return null;
            }
            _position++;
            return nextItem;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _base.Dispose();
            _insert.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
