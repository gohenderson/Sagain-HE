// Ported from net/sf/saxon/functions/AccessorFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The functions that get a component of a date, time, duration or QName, such as
/// <c>fn:year-from-date()</c>.
/// </summary>
/// <remarks>Java's nested enum <c>AccessorFn.Component</c> is <see cref="AccessorComponent"/>.</remarks>
internal abstract class AccessorFn : ScalarSystemFunction
{
    /// <summary>The component that the function gets.</summary>
    public abstract AccessorComponent ComponentId { get; }

    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context)
    {
        if (arg is null)
        {
            throw new ArgumentNullException(nameof(arg));
        }
        return ((AtomicValue)arg).GetComponent(ComponentId);
    }

    /// <summary>The function <c>fn:year-from-dateTime()</c>.</summary>
    public class YearFromDateTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Year;
    }

    /// <summary>The function <c>fn:month-from-dateTime()</c>.</summary>
    public class MonthFromDateTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Month;
    }

    /// <summary>The function <c>fn:day-from-dateTime()</c>.</summary>
    public class DayFromDateTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Day;
    }

    /// <summary>The function <c>fn:hours-from-dateTime()</c>.</summary>
    public class HoursFromDateTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Hours;
    }

    /// <summary>The function <c>fn:minutes-from-dateTime()</c>.</summary>
    public class MinutesFromDateTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Minutes;
    }

    /// <summary>The function <c>fn:seconds-from-dateTime()</c>.</summary>
    public class SecondsFromDateTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Seconds;
    }

    /// <summary>The function <c>fn:timezone-from-dateTime()</c>.</summary>
    public class TimezoneFromDateTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Timezone;
    }

    /// <summary>The function <c>fn:year-from-date()</c>.</summary>
    public class YearFromDate : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Year;
    }

    /// <summary>The function <c>fn:month-from-date()</c>.</summary>
    public class MonthFromDate : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Month;
    }

    /// <summary>The function <c>fn:day-from-date()</c>.</summary>
    public class DayFromDate : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Day;
    }

    /// <summary>The function <c>fn:timezone-from-date()</c>.</summary>
    public class TimezoneFromDate : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Timezone;
    }

    /// <summary>The function <c>fn:hours-from-time()</c>.</summary>
    public class HoursFromTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Hours;
    }

    /// <summary>The function <c>fn:minutes-from-time()</c>.</summary>
    public class MinutesFromTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Minutes;
    }

    /// <summary>The function <c>fn:seconds-from-time()</c>.</summary>
    public class SecondsFromTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Seconds;
    }

    /// <summary>The function <c>fn:timezone-from-time()</c>.</summary>
    public class TimezoneFromTime : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Timezone;
    }

    /// <summary>The function <c>fn:years-from-duration()</c>.</summary>
    public class YearsFromDuration : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Year;
    }

    /// <summary>The function <c>fn:months-from-duration()</c>.</summary>
    public class MonthsFromDuration : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Month;
    }

    /// <summary>The function <c>fn:days-from-duration()</c>.</summary>
    public class DaysFromDuration : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Day;
    }

    /// <summary>The function <c>fn:hours-from-duration()</c>.</summary>
    public class HoursFromDuration : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Hours;
    }

    /// <summary>The function <c>fn:minutes-from-duration()</c>.</summary>
    public class MinutesFromDuration : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Minutes;
    }

    /// <summary>The function <c>fn:seconds-from-duration()</c>.</summary>
    public class SecondsFromDuration : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Seconds;
    }

    /// <summary>The function <c>fn:local-name-from-QName()</c>.</summary>
    public class LocalNameFromQName : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.LocalName;
    }

    /// <summary>The function <c>fn:prefix-from-QName()</c>.</summary>
    public class PrefixFromQName : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Prefix;
    }

    /// <summary>The function <c>fn:namespace-uri-from-QName()</c>.</summary>
    public class NamespaceUriFromQName : AccessorFn
    {
        /// <inheritdoc/>
        public override AccessorComponent ComponentId => AccessorComponent.Namespace;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AccessorFnElaborator();

    /// <summary>Evaluates a call on an accessor function.</summary>
    public class AccessorFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var fn = (AccessorFn)fnc.TargetFunction;
            var component = fn.ComponentId;
            var argEval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            var nullable = Cardinality.AllowsZero(fnc.GetArg(0).Cardinality);
            return context =>
            {
                var @base = (AtomicValue?)argEval(context);
                if (nullable && @base is null)
                {
                    return null;
                }
                return @base!.GetComponent(component);
            };
        }
    }
}
