// Ported from net/sf/saxon/expr/elab/Elaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Str;
using Saxon.Value;

namespace Saxon.Expr.Elab;

/// <summary>
/// Turns an expression into functions of the dynamic context that evaluate it: the heart of
/// how Saxon 13 evaluates expressions.
/// </summary>
/// <remarks>
/// <para>
/// Evaluation has two stages: elaboration makes a function (a delegate) of the context, once
/// per expression; evaluation calls it, as often as needed, in any thread. There are
/// functions for each way of evaluating: pull (an iterator), item, boolean (the effective
/// boolean value) and string. Each kind of expression has its own elaborator subclass.
/// </para>
/// <para>
/// Not yet ported: push evaluation (<c>elaborateForPush</c>, which writes to an
/// <c>Outputter</c>: <c>event</c>) and update evaluation (XQuery Update).
/// </para>
/// </remarks>
public abstract class Elaborator
{
    private Expression? _expression;

    /// <summary>The expression being elaborated.</summary>
    public virtual Expression Expression
    {
        get => _expression ?? throw new InvalidOperationException("No expression");
        set => _expression = value;
    }

    /// <summary>The configuration.</summary>
    protected Configuration Configuration => Expression.Configuration;

    /// <summary>
    /// A function that evaluates the expression eagerly, to a grounded value: as an item if it
    /// has at most one, otherwise by reading an iterator.
    /// </summary>
    public virtual ISequenceEvaluator Eagerly()
    {
        var expr = Expression;
        var m = expr.GetImplementationMethod();
        if ((m & Expression.EvaluateMethod) != 0 && !Cardinality.AllowsMany(expr.Cardinality))
        {
            return new SingleItemEvaluator(ElaborateForItem());
        }
        return new EagerPullEvaluator(ElaborateForPull());
    }

    /// <summary>A function that evaluates the expression lazily, where that's allowed.</summary>
    /// <param name="repeatable">Whether the result must be readable more than once.</param>
    /// <param name="lazyEvaluationRequired">
    /// Whether it must be lazy, for example to avoid errors or side effects after being
    /// lifted out of a loop.
    /// </param>
    public virtual ISequenceEvaluator Lazily(bool repeatable, bool lazyEvaluationRequired)
    {
        var expr = Expression;
        if (lazyEvaluationRequired)
        {
            return new MemoClosureEvaluator(expr, ElaborateForPull());
        }
        if (!expr.SupportsLazyEvaluation())
        {
            return Eagerly();
        }
        if (expr is Literal)
        {
            return Eagerly();
        }
        if (repeatable)
        {
            return new LearningEvaluator(expr, new MemoClosureEvaluator(expr, ElaborateForPull()));
        }
        return new LazyPullEvaluator(ElaborateForPull());
    }

    /// <summary>A function that evaluates the expression as an iterator.</summary>
    public abstract PullEvaluator ElaborateForPull();

    /// <summary>
    /// A function that evaluates the expression as one item, or null for an empty sequence.
    /// Only for expressions with at most one item.
    /// </summary>
    public abstract ItemEvaluator ElaborateForItem();

    /// <summary>A function that evaluates the expression's effective boolean value.</summary>
    public abstract BooleanEvaluator ElaborateForBoolean();

    /// <summary>A function that evaluates <c>fn:string()</c> of the expression's result.</summary>
    /// <param name="zeroLengthWhenAbsent">
    /// Whether an empty result gives a zero-length string (otherwise null). No effect for
    /// expressions that never return an empty sequence.
    /// </param>
    public abstract UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent);

    /// <summary>A function that evaluates <c>fn:string()</c> of the expression's result, as a .NET string.</summary>
    /// <param name="zeroLengthWhenAbsent">Whether an empty result gives a zero-length string (otherwise null).</param>
    public virtual StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
    {
        var evaluator = ElaborateForUnicodeString(zeroLengthWhenAbsent);
        return context =>
        {
            var u = evaluator(context);
            return u is null ? HandleNullString(zeroLengthWhenAbsent) : u.ToString();
        };
    }

    /// <summary>A zero-length string or null, as asked.</summary>
    /// <param name="zeroLengthWhenAbsent">Whether to give a zero-length string.</param>
    protected static UnicodeString? HandleNullUnicodeString(bool zeroLengthWhenAbsent) =>
        zeroLengthWhenAbsent ? EmptyUnicodeString.Instance : null;

    /// <summary>The string, or for null, a zero-length string or null, as asked.</summary>
    /// <param name="str">The string, or null.</param>
    /// <param name="zeroLengthWhenAbsent">Whether to give a zero-length string for null.</param>
    protected static UnicodeString? HandlePossiblyNullUnicodeString(UnicodeString? str, bool zeroLengthWhenAbsent) =>
        str is null && zeroLengthWhenAbsent ? EmptyUnicodeString.Instance : str;

    /// <summary>A zero-length string or null, as asked.</summary>
    /// <param name="zeroLengthWhenAbsent">Whether to give a zero-length string.</param>
    protected static string? HandleNullString(bool zeroLengthWhenAbsent) => zeroLengthWhenAbsent ? "" : null;

    /// <summary>The string, or for null, a zero-length string or null, as asked.</summary>
    /// <param name="str">The string, or null.</param>
    /// <param name="zeroLengthWhenAbsent">Whether to give a zero-length string for null.</param>
    protected static string? HandlePossiblyNullString(string? str, bool zeroLengthWhenAbsent) =>
        str is null && zeroLengthWhenAbsent ? "" : str;
}
