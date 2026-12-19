// Ported from net/sf/saxon/functions/hof/FoldLeftFn.java (Saxon-HE 13.1).
// Copyright (c) 2013-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Functions.Hof;

/// <summary>The function <c>fn:fold-left()</c>, a standard function in XPath 3.0.</summary>
internal class FoldLeftFn : FoldingFunction
{
    /// <inheritdoc/>
    public override IFold GetFold(IXPathContext context, params ISequence[] additionalArguments)
    {
        if (additionalArguments is null)
        {
            throw new ArgumentNullException(nameof(additionalArguments));
        }
        var arg0 = additionalArguments[0];
        return new FoldLeftFold(context, arg0.Materialize(), (IFunctionItem)additionalArguments[1].Head()!);
    }

    /// <summary>The fold for one call of <c>fn:fold-left()</c>.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: FoldLeftFn.FoldLeftFold.")]
    public sealed class FoldLeftFold : IFold
    {
        private readonly IXPathContext _context;
        private readonly IFunctionItem _function;
        private readonly ISequence[] _argArray;
        private ISequence _data;
        private int _counter;

        /// <summary>Creates the fold.</summary>
        /// <param name="context">The dynamic context.</param>
        /// <param name="zero">The initial value.</param>
        /// <param name="function">The function to apply.</param>
        public FoldLeftFold(IXPathContext context, IGroundedValue zero, IFunctionItem function)
        {
            _context = context;
            _function = function ?? throw new ArgumentNullException(nameof(function));
            _data = zero;
            _argArray = new ISequence[function.Arity];
        }

        /// <inheritdoc/>
        public void ProcessItem(IItem item)
        {
            _argArray[0] = _data;
            _argArray[1] = item;
            // The result can be returned as a lazy sequence. Since we are passing it to a user-defined
            // function which can read it repeatedly, we need at the very least to wrap it in a memo sequence.
            // But wrapping them too deeply can cause a stack overflow when the unwrapping finally
            // takes place; so to avoid this, we periodically ground the value as a real in-memory concrete
            // sequence. We don't want to do this every time because it involves allocating memory.
            var result = DynamicCall(_function, _context, _argArray);
            _data = _counter++ % 32 == 0 ? result.Materialize() : result;
        }

        /// <inheritdoc/>
        public bool IsFinished => false;

        /// <inheritdoc/>
        public ISequence Result() => _data;
    }

    /// <summary>The result item type: the result item type of the function argument, where known.</summary>
    /// <param name="args">The actual arguments.</param>
    public override IItemType GetResultItemType(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        // Item type of the result is the same as the result item type of the argument function
        var functionArgType = args[2].ItemType;
        // will always be a function type once the query has been successfully type-checked
        return functionArgType is AnyFunctionType aft ? aft.ResultType.PrimaryType : AnyItemType.Instance;
    }
}
