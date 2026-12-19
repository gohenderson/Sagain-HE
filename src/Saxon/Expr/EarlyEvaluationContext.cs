// Ported from net/sf/saxon/expr/EarlyEvaluationContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A dynamic context for evaluating expressions at compile time (constant folding): it has no
/// focus, no variables and no current date and time, so evaluation that needs them fails.
/// </summary>
/// <remarks>
/// What needs a dynamic context fails as the Java's <c>notAllowed()</c> does: a
/// <see cref="NotSupportedException"/> (Java <c>UnsupportedOperationException</c>) whose inner
/// exception is a <see cref="NoDynamicContextException"/>, which callers doing early evaluation
/// (<see cref="FunctionCall.PreEvaluate"/>) catch to leave the expression unevaluated. The major
/// context, which the Java gives as null, fails the same way, as it isn't nullable here.
/// </remarks>
internal class EarlyEvaluationContext : IXPathContext
{
    /// <summary>Creates the context.</summary>
    /// <param name="config">The configuration.</param>
    public EarlyEvaluationContext(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>Not available: there are no local variables.</summary>
    /// <param name="slotNumber">The slot number.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public ISequence? EvaluateLocalVariable(int slotNumber) => throw NotAllowed();

    /// <summary>Null: there is no caller; setting it does nothing.</summary>
    public IXPathContext? Caller
    {
        get => null;
        set { }
    }

    /// <summary>Not available (null in the Java).</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public XPathContextMajor MajorContext => throw NotAllowed();

    /// <inheritdoc/>
    public Configuration Configuration { get; }

    /// <summary>Null: there is no context item.</summary>
    public IItem? ContextItem => null;

    /// <summary>Null: there is no controller.</summary>
    public Controller? Controller => null;

    /// <summary>Null: there is no focus; setting it isn't allowed.</summary>
    /// <exception cref="NotSupportedException">When set.</exception>
    public IFocusIterator? CurrentIterator
    {
        get => null;
        set => throw NotAllowed();
    }

    /// <summary>Fails: the context item is absent.</summary>
    /// <exception cref="XPathException">Always (XPDY0002).</exception>
    public int GetLast() => throw new XPathException("The context item is absent", "XPDY0002");

    /// <summary>Fails: the context item is absent.</summary>
    /// <exception cref="XPathException">Always (XPDY0002).</exception>
    public bool IsAtLast() => throw new XPathException("The context item is absent", "XPDY0002");

    /// <inheritdoc/>
    public NamePool NamePool => Configuration.NamePool;

    /// <summary>Not available.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public StackFrame StackFrame => throw NotAllowed();

    /// <summary>Not available.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public XPathContextMajor NewCleanContext() => throw NotAllowed();

    /// <summary>A new context, with a new controller.</summary>
    public XPathContextMajor NewContext() => new Controller(Configuration).NewXPathContext();

    /// <summary>A new minor context, from a new context with a new controller.</summary>
    public XPathContextMinor NewMinorContext() => NewContext().NewMinorContext();

    /// <summary>Not available.</summary>
    /// <param name="iter">The iterator.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public IFocusIterator TrackFocus(ISequenceIterator iter) => throw NotAllowed();

    /// <summary>Not available: there are no local variables.</summary>
    /// <param name="slotNumber">The slot number.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void SetLocalVariable(int slotNumber, ISequence value) => throw NotAllowed();

    /// <summary>Fails: the current date and time aren't known at compile time.</summary>
    /// <exception cref="NoDynamicContextException">Always.</exception>
    public DateTimeValue CurrentDateTime => throw new NoDynamicContextException("current-dateTime");

    /// <summary><see cref="CalendarValue.MissingTimezone"/>: the implicit timezone isn't known at compile time.</summary>
    public int ImplicitTimezone => CalendarValue.MissingTimezone;

    /// <inheritdoc/>
    public XPathException? CurrentException => null;

    /// <summary>The configuration's resource resolver.</summary>
    public Lib.IResourceResolver? ResourceResolver => Configuration.ResourceResolver;

    /// <inheritdoc/>
    public Lib.IErrorReporter ErrorReporter => Configuration.MakeErrorReporter();

    /// <inheritdoc/>
    public Sort.IGroupIterator? CurrentGroupIterator => throw NotAllowed();

    /// <inheritdoc/>
    public Sort.MergeGroupingIterator? CurrentMergeGroupIterator => throw NotAllowed();

    /// <summary>Null: there is no current regex match.</summary>
    public Regex.IRegexIterator? CurrentRegexIterator => null;

    /// <summary>Zero: setting it does nothing.</summary>
    public int TemporaryOutputState
    {
        get => 0;
        set { }
    }

    /// <summary>Null: setting it does nothing.</summary>
    public string? CurrentOutputUri
    {
        get => null;
        set { }
    }

    /// <inheritdoc/>
    public Instruct.ParameterSet? LocalParameters => throw NotAllowed();

    /// <inheritdoc/>
    public Instruct.ParameterSet? TunnelParameters => throw NotAllowed();

    /// <inheritdoc/>
    public Component? CurrentComponent => throw NotAllowed();

    /// <inheritdoc/>
    public Component.M? CurrentMode => throw NotAllowed();

    /// <inheritdoc/>
    public Trans.Rules.Rule? CurrentTemplateRule => null;

    /// <inheritdoc/>
    public int UseLocalParameter(StructuredQName paramName, int slotNumber, bool isTunnel) =>
        Instruct.ParameterSet.NotSupplied;

    /// <inheritdoc/>
    public Component? GetTargetComponent(int bindingSlot) => null;

    private static NotSupportedException NotAllowed()
    {
        const string message = "Internal error: early evaluation of subexpression with no context";
        return new NotSupportedException(message, new NoDynamicContextException(message));
    }

    /// <inheritdoc/>
    public IEnumerable<Trace.ContextStackFrame> IterateStackFrames() => [];
}
