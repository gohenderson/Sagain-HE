// Ported from net/sf/saxon/functions/DynamicContextAccessor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// A function that gets a value from the dynamic context, such as <c>fn:current-dateTime()</c>.
/// </summary>
/// <remarks>Java's <c>bindContext()</c>, for function items, isn't ported.</remarks>
internal abstract class DynamicContextAccessor : SystemFunction, IArityZeroFunction
{
    /// <summary>Gets the value.</summary>
    /// <param name="context">The dynamic context.</param>
    public abstract AtomicValue Evaluate(IXPathContext context);

    /// <inheritdoc/>
    public ISequence Call0(IXPathContext context) => Evaluate(context);

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) => Evaluate(context);

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        var call = new AccessorCall(this, arguments);
        call.SetRetainedStaticContext(LocalRetainedStaticContext);
        return call;
    }

    /// <summary>A call on the function. (An anonymous class in the Java.)</summary>
    private sealed class AccessorCall : SystemFunctionCall
    {
        private readonly DynamicContextAccessor _fn;

        public AccessorCall(DynamicContextAccessor fn, Expression[] arguments)
            : base(fn, arguments)
        {
            _fn = fn;
        }

        public override IItem? EvaluateItem(IXPathContext context) => _fn.Evaluate(context);

        public override int IntrinsicDependencies => StaticProperty.DependsOnRuntimeEnvironment;
    }

    /// <summary>The function <c>fn:implicit-timezone()</c>.</summary>
    public class ImplicitTimezone : DynamicContextAccessor
    {
        /// <inheritdoc/>
        public override AtomicValue Evaluate(IXPathContext context)
        {
            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            return DateTimeValue.GetCurrentDateTime(context).GetComponent(AccessorComponent.Timezone)!;
        }
    }

    /// <summary>The function <c>fn:current-dateTime()</c>.</summary>
    public class CurrentDateTime : DynamicContextAccessor
    {
        /// <inheritdoc/>
        public override AtomicValue Evaluate(IXPathContext context)
        {
            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            return DateTimeValue.GetCurrentDateTime(context);
        }
    }

    /// <summary>The function <c>fn:current-date()</c>.</summary>
    public class CurrentDate : DynamicContextAccessor
    {
        /// <inheritdoc/>
        public override AtomicValue Evaluate(IXPathContext context)
        {
            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            return DateTimeValue.GetCurrentDateTime(context).ToDateValue();
        }
    }

    /// <summary>The function <c>fn:current-time()</c>.</summary>
    public class CurrentTime : DynamicContextAccessor
    {
        /// <inheritdoc/>
        public override AtomicValue Evaluate(IXPathContext context)
        {
            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            return DateTimeValue.GetCurrentDateTime(context).ToTimeValue();
        }
    }

    /// <summary>The function <c>fn:default-language()</c>.</summary>
    public class DefaultLanguage : DynamicContextAccessor
    {
        /// <inheritdoc/>
        public override AtomicValue Evaluate(IXPathContext context)
        {
            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            return new StringValue(context.Configuration.DefaultLanguage, BuiltInAtomicType.Language);
        }
    }
}
