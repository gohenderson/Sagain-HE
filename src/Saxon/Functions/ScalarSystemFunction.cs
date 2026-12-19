// Ported from net/sf/saxon/functions/ScalarSystemFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// A built-in function of one optional argument that gives an atomic value (or nothing) for
/// each value of the argument, and a fixed result for an empty argument.
/// </summary>
internal abstract class ScalarSystemFunction : SystemFunction, IArityOneFunction
{
    /// <inheritdoc/>
    public ISequence Call1(IXPathContext context, ISequence arg0)
    {
        if (arg0 is null)
        {
            throw new ArgumentNullException(nameof(arg0));
        }
        return SequenceTool.ItemOrEmpty(Evaluate(arg0.Head()!, context));
    }

    /// <summary>The result for a value of the argument.</summary>
    /// <param name="arg">The argument's value.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    public abstract AtomicValue? Evaluate(IItem arg, IXPathContext context);

    /// <summary>The result when the argument is empty: by default, the empty sequence.</summary>
    public virtual ISequence ResultWhenEmpty() => EmptySequence.Instance;

    /// <inheritdoc/>
    public sealed override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var val0 = arguments[0].Head();
        if (val0 is null)
        {
            return ResultWhenEmpty();
        }
        return SequenceTool.ItemOrEmpty(Evaluate(val0, context));
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        var call = new ScalarCall(this, arguments);
        call.SetRetainedStaticContext(RetainedStaticContext);
        return call;
    }

    /// <summary>A call that evaluates its argument as a single item. (An anonymous class in the Java.)</summary>
    private sealed class ScalarCall : SystemFunctionCall
    {
        private readonly ScalarSystemFunction _fn;

        public ScalarCall(ScalarSystemFunction fn, Expression[] arguments)
            : base(fn, arguments)
        {
            _fn = fn;
        }

        public override IItem? EvaluateItem(IXPathContext context)
        {
            var val = GetArg(0).EvaluateItem(context);
            return val is null ? (AtomicValue?)_fn.ResultWhenEmpty().Head() : _fn.Evaluate(val, context);
        }
    }
}
