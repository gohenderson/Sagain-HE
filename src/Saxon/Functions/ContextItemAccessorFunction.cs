// Ported from net/sf/saxon/functions/ContextItemAccessorFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The zero-argument form of a function whose one-argument form takes the context item, such
/// as <c>name()</c>: a call on it is made a call on the one-argument form with <c>.</c> as the
/// argument.
/// </summary>
/// <remarks>
/// <c>bindContext</c>, which binds the function to a context as a function item, and XPath
/// 4.0's parcels aren't ported.
/// </remarks>
internal class ContextItemAccessorFunction : ContextAccessorFunction
{
    /// <summary>The function's result for a context item.</summary>
    /// <param name="item">The context item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public virtual IGroundedValue Evaluate(IItem item, IXPathContext context)
    {
        var f = MakeFunction(Details.Name.LocalPart, RetainedStaticContext, 1);
        return f.Call(context, [item]).Materialize();
    }

    /// <inheritdoc/>
    /// <summary>
    /// The function bound to the context item: a function that returns the value for that item
    /// (or, with no context item in XPath 3.1, one that raises XPDY0002 when called).
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    public override IFunctionItem BindContext(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var ci = context.ContextItem;
        if (ci is null)
        {
            if (RetainedStaticContext.PackageData.HostLanguageVersion < 40)
            {
                var fit = new SpecificFunctionType([], SequenceType.AnySequence);
                return new CallableFunction(new SymbolicName.F(FunctionName, 0),
                    (cxt, args) => throw new XPathException("Context item for " + FunctionName.DisplayName + " is absent", "XPDY0002"),
                    fit);
            }
            throw new XPathException("Context item for " + FunctionName.DisplayName + " is absent", "XPDY0002");
        }
        return new ConstantFunction(FunctionName, Evaluate(ci, context), FunctionItemType.ResultType);
    }

    /// <summary>Calls the function on the context item (it shouldn't be called, but is handled if it is).</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The arguments (none).</param>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var contextItem = context.ContextItem
            ?? throw new XPathException("Dynamic call to context-dependent function with no bound context", "XPDY0002");
        return Evaluate(contextItem, context);
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        Expression arg = new ContextItemExpression();
        if (FunctionName.HasUri(NamespaceUri.Saxon))
        {
            var entry = Details;
            return entry.FunctionSet.MakeFunction(entry.Name.LocalPart, 1).MakeFunctionCall(arg);
        }
        return MakeCall(FunctionName.LocalPart, RetainedStaticContext, arg);
    }

    /// <summary>A call on the one-argument form, with <c>.</c> as the argument.</summary>
    public Expression MakeContextItemExplicit() =>
        MakeCall(FunctionName.LocalPart, RetainedStaticContext, new ContextItemExpression());

    /// <summary>
    /// The zero-argument form of a function whose one-argument form takes a string, such as
    /// <c>string-length()</c>: the argument is <c>string(.)</c>.
    /// </summary>
    public class StringAccessor : ContextItemAccessorFunction
    {
        /// <inheritdoc/>
        public override Expression MakeFunctionCall(params Expression[] arguments)
        {
            Expression ci = new ContextItemExpression();
            var sv = MakeCall("string", RetainedStaticContext, ci);
            return MakeCall(FunctionName.LocalPart, RetainedStaticContext, sv);
        }

        /// <inheritdoc/>
        public override IGroundedValue Evaluate(IItem item, IXPathContext context)
        {
            if (item is null)
            {
                throw new ArgumentNullException(nameof(item));
            }
            var f = MakeFunction(Details.Name.LocalPart, RetainedStaticContext, 1);
            var val = new StringValue(item.UnicodeStringValue);
            return f.Call(context, [val]).Materialize();
        }
    }

    /// <summary>The function <c>number()</c> with no argument: the argument is <c>data(.)</c>.</summary>
    public class Number_0 : ContextItemAccessorFunction
    {
        /// <inheritdoc/>
        public override Expression MakeFunctionCall(params Expression[] arguments)
        {
            Expression ci = new ContextItemExpression();
            var sv = MakeCall("data", RetainedStaticContext, ci);
            return MakeCall(FunctionName.LocalPart, RetainedStaticContext, sv);
        }

        /// <inheritdoc/>
        public override IGroundedValue Evaluate(IItem item, IXPathContext context)
        {
            if (item is null)
            {
                throw new ArgumentNullException(nameof(item));
            }
            var f = MakeFunction(Details.Name.LocalPart, RetainedStaticContext, 1);
            var val = item.Atomize();
            switch (val.Length)
            {
                case 0:
                    return DoubleValue.NaN;
                case 1:
                    return f.Call(context, [val.Head()!]).Materialize();
                default:
                    var err = new XPathException(
                        "When number() is called with no arguments, the atomized value of the context node must " +
                        "not be a sequence of several atomic values", "XPTY0004");
                    err.IsTypeError = true;
                    throw err;
            }
        }
    }
}
