// Ported from net/sf/saxon/expr/elab/Elaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;
using Sagain.Value;

namespace Sagain.Expr.Elab;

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
/// Push evaluation (<see cref="ElaborateForPush"/>, which writes to an <see cref="Event.IOutputter"/>)
/// is what node constructors use. In the Java every elaborator implements it; here it has a
/// default, which reads the pull function and appends each item, the way the Java's pull
/// and item elaborators do it, and the constructors and blocks override it. A push function
/// may return a tail call (<see cref="Instruct.ITailCall"/>) for its caller to make. Not ported:
/// update evaluation (XQuery Update).
/// </para>
/// </remarks>
internal abstract class Elaborator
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
    /// has at most one, otherwise by reading an iterator, or by pushing it if it has no
    /// iterate method.
    /// </summary>
    public virtual ISequenceEvaluator Eagerly()
    {
        var expr = Expression;
        var m = expr.GetImplementationMethod();
        if ((m & Expression.EvaluateMethod) != 0 && !Cardinality.AllowsMany(expr.Cardinality))
        {
            return new SingleItemEvaluator(ElaborateForItem());
        }
        if ((m & Expression.IterateMethod) != 0)
        {
            return new EagerPullEvaluator(ElaborateForPull());
        }
        return new EagerPushEvaluator(ElaborateForPush());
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

    /// <summary>A function that evaluates the expression by writing its result to an outputter.</summary>
    /// <remarks>By default it reads the pull function and appends each item (Java <c>PullElaborator.elaborateForPush</c>).</remarks>
    public virtual PushEvaluator ElaborateForPush()
    {
        var pull = ElaborateForPull();
        return (output, context) =>
        {
            var iter = pull(context);
            for (var it = iter.Next(); it is not null; it = iter.Next())
            {
                output.Append(it);
            }
            return null;
        };
    }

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
