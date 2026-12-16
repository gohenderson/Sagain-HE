// New in the port: the check that stands in for Java's catchable StackOverflowError.
// .NET can't catch a stack overflow (it ends the process), so recursion that follows the
// input's depth checks for stack before going deeper.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Runtime.CompilerServices;
using Sagain.Api;
using Sagain.Expr;

namespace Sagain.Trans;

/// <summary>
/// What the port does about deep recursion, where the Java relies on a catchable
/// <c>StackOverflowError</c>: a check for stack before a recursive call, and a way for a
/// <c>catch</c> clause to add to an error without catching it.
/// </summary>
/// <remarks>
/// <para>In the Java, recursion that goes too deep ends in a <c>StackOverflowError</c>, which Saxon
/// catches in places (to raise SXLM0001) and which an application can catch anywhere. In .NET
/// a stack overflow ends the process and nothing can catch it, so each recursion whose depth
/// follows the input (the nesting of a document, or of a stylesheet's or query's calls) calls
/// <see cref="Check(string, string, ILocation?, IXPathContext?)"/> first.</para>
/// <para>.NET also differs in what an exception costs on its way up a deep stack. A
/// <c>catch</c> block that throws (the same exception again, or a new one) keeps its own frames on
/// the stack, on top of the frame that threw, until the new exception is handled: the stack
/// isn't unwound until a <c>catch</c> block completes. Saxon's evaluators catch an error at each
/// level to add its location and context and throw it again, so an error raised a few
/// thousand calls deep would need several kilobytes of stack for every level it passes, and
/// overflow the stack on its way out. So on a path that evaluates expressions, a <c>catch</c>
/// clause that only adds to the error does it in an exception filter that declines the
/// exception (<see cref="PassOn"/>), which uses no stack and catches nothing; and one that
/// must throw something else does so after its <c>catch</c> block has completed
/// (ARCHITECTURE.md, "Deep recursion").</para>
/// </remarks>
internal static class StackGuard
{
    /// <summary>The message for recursion over a tree of nodes that is too deep.</summary>
    public const string TreeTooDeep = "The tree of nodes is too deeply nested to process: the stack is nearly full";

    /// <summary>The message for recursion over nested arrays and maps that is too deep.</summary>
    public const string ValueTooDeep = "The arrays or maps are too deeply nested to process: the stack is nearly full";

    /// <summary>The message for an expression that is too deeply nested for the compiler.</summary>
    public const string ExpressionTooDeep = "The expression is too deeply nested to compile: the stack is nearly full";

    /// <summary>The message for a stylesheet whose instructions are too deeply nested for the compiler.</summary>
    public const string StylesheetTooDeep = "The stylesheet is too deeply nested to compile: the stack is nearly full";

    /// <summary>The message for an expression that is too deeply nested to evaluate.</summary>
    public const string EvaluationTooDeep = "The expression is too deeply nested to evaluate: the stack is nearly full";

    /// <summary>The message for a regular expression that is too deeply nested for its compiler.</summary>
    public const string RegexTooDeep = "The regular expression is too deeply nested to compile: the stack is nearly full";

    /// <summary>Raises an error if the thread's stack is nearly full.</summary>
    /// <param name="message">The error's message.</param>
    /// <param name="errorCode">The error's code.</param>
    /// <param name="location">Where the recursive call is, if known.</param>
    /// <param name="context">The dynamic context, if there is one.</param>
    /// <exception cref="XPathException.StackOverflow">The stack is nearly full.</exception>
    public static void Check(string message, string errorCode, ILocation? location, IXPathContext? context)
    {
#if NETFRAMEWORK
        try
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
        }
        catch (InsufficientExecutionStackException)
        {
            throw Overflow(message, errorCode, location, context);
        }
#else
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw Overflow(message, errorCode, location, context);
        }
#endif
    }

    /// <summary>
    /// Raises SXLM0001, as a static error, if the thread's stack is nearly full: for the
    /// compiler's passes over an expression or a stylesheet, which recurse once (or more) for
    /// each level of nesting in the source.
    /// </summary>
    /// <param name="message">The error's message.</param>
    /// <param name="location">Where in the source the compiler is, if known.</param>
    /// <exception cref="XPathException.StackOverflow">The stack is nearly full.</exception>
    public static void CheckStatic(string message, ILocation? location = null)
    {
#if NETFRAMEWORK
        try
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
        }
        catch (InsufficientExecutionStackException)
        {
            throw Overflow(message, SaxonErrorCode.SXLM0001, location, null).AsStaticError();
        }
#else
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw Overflow(message, SaxonErrorCode.SXLM0001, location, null).AsStaticError();
        }
#endif
    }

    /// <summary>Raises SXLM0001 if the thread's stack is nearly full.</summary>
    /// <param name="message">The error's message.</param>
    /// <exception cref="XPathException.StackOverflow">The stack is nearly full.</exception>
    public static void Check(string message) => Check(message, SaxonErrorCode.SXLM0001, null, null);

    /// <summary>
    /// False, always: for an exception filter that adds to an error and lets it pass, as in
    /// <c>catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(loc))) { throw; }</c>,
    /// in place of a <c>catch</c> block that adds to the error and throws it again.
    /// </summary>
    /// <remarks>
    /// The filter runs as the exception passes the frame, innermost frame first, as the
    /// <c>catch</c> blocks would have; the block is never entered. A later <c>catch</c> clause of
    /// the same <c>try</c> is still tried, so one for <see cref="Exception"/> must leave
    /// <see cref="XPathException"/> out.
    /// </remarks>
    /// <param name="error">The error, with whatever the filter added to it.</param>
    public static bool PassOn(XPathException error) => false;

    private static XPathException Overflow(string message, string errorCode, ILocation? location, IXPathContext? context)
    {
        var e = new XPathException.StackOverflow(message, errorCode, location);
        return context is null ? e : e.WithXPathContext(context);
    }
}
