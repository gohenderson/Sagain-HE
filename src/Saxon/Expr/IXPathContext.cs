// Ported from net/sf/saxon/expr/XPathContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// The dynamic context of an evaluation: the focus (context item, position and size), the
/// local variables, the controller, and the calling context.
/// </summary>
/// <remarks>
/// <para>
/// A <em>major</em> context (<see cref="XPathContextMajor"/>) is made where a new stack frame
/// or other state starts, for example for a function call; a <em>minor</em> context
/// (<see cref="XPathContextMinor"/>) is made where only the focus changes, as in a path
/// expression.
/// </para>
/// <para>
/// Not ported: thread managers (<c>getThreadManager</c>, <c>waitForChildThreads</c>:
/// multithreading, Saxon-EE).
/// </para>
/// </remarks>
internal interface IXPathContext
{
    /// <summary>A new major context, copying this one's state, with this one as its caller.</summary>
    XPathContextMajor NewContext();

    /// <summary>A new major context with nothing but the controller.</summary>
    XPathContextMajor NewCleanContext();

    /// <summary>A new minor context, copying this one's state, with this one as its caller.</summary>
    XPathContextMinor NewMinorContext();

    /// <summary>The controller, or null.</summary>
    Controller? Controller { get; }

    /// <summary>The configuration.</summary>
    Configuration Configuration { get; }

    /// <summary>The name pool.</summary>
    NamePool NamePool { get; }

    /// <summary>The calling context, or null.</summary>
    IXPathContext? Caller { get; set; }

    /// <summary>The nearest major context: this one, or a caller.</summary>
    XPathContextMajor MajorContext { get; }

    /// <summary>Makes an iterator track the focus, and makes it the current iterator.</summary>
    /// <param name="iter">The iterator.</param>
    /// <returns>The focus-tracking iterator.</returns>
    IFocusIterator TrackFocus(ISequenceIterator iter);

    /// <summary>The iterator whose current item is the context item, or null if the focus is absent.</summary>
    IFocusIterator? CurrentIterator { get; set; }

    /// <summary>The context item, or null if it is absent.</summary>
    IItem? ContextItem { get; }

    /// <summary>The context size (the value of <c>last()</c>).</summary>
    /// <exception cref="XPathException">The focus is absent (XPDY0002).</exception>
    int GetLast();

    /// <summary>Whether the context position is the last.</summary>
    /// <exception cref="XPathException">The focus is absent (XPDY0002).</exception>
    bool IsAtLast();

    /// <summary>The local variables.</summary>
    StackFrame StackFrame { get; }

    /// <summary>The value of a local variable.</summary>
    /// <param name="slotNumber">The variable's slot.</param>
    ISequence? EvaluateLocalVariable(int slotNumber);

    /// <summary>Sets a local variable (to a repeatable form of the value).</summary>
    /// <param name="slotNumber">The variable's slot.</param>
    /// <param name="value">The value.</param>
    void SetLocalVariable(int slotNumber, ISequence value);

    /// <summary>The current date and time, fixed for the whole evaluation.</summary>
    DateTimeValue CurrentDateTime { get; }

    /// <summary>The implicit timezone, in minutes.</summary>
    int ImplicitTimezone { get; }

    /// <summary>
    /// The error caught by the innermost <c>try</c>/<c>catch</c> whose <c>catch</c> is being
    /// evaluated, or null. (Java <c>getCurrentException()</c>.)
    /// </summary>
    XPathException? CurrentException { get; }

    /// <summary>
    /// The resource resolver for <c>doc()</c>, <c>document()</c> and their relatives, asked
    /// before the configuration's: one set on this context, or else the controller's; null if
    /// there's neither. (Java <c>getResourceResolver()</c>.)
    /// </summary>
    Lib.IResourceResolver? ResourceResolver { get; }

    /// <summary>
    /// The error reporter: one set on this context, or else the controller's, which in turn
    /// defaults to the configuration's. (Java <c>getErrorReporter()</c>.)
    /// </summary>
    Lib.IErrorReporter ErrorReporter { get; }

    /// <summary>
    /// The iterator over the groups of the innermost <c>xsl:for-each-group</c>, for
    /// <c>current-group()</c> and <c>current-grouping-key()</c>, or null.
    /// </summary>
    Sort.IGroupIterator? CurrentGroupIterator { get; }

    /// <summary>
    /// The iterator over the groups of the innermost <c>xsl:merge</c>, for
    /// <c>current-merge-group()</c> and <c>current-merge-key()</c>, or null.
    /// </summary>
    Sort.MergeGroupingIterator? CurrentMergeGroupIterator { get; }

    /// <summary>
    /// The iterator over the substrings of the innermost <c>xsl:analyze-string</c>, for
    /// <c>regex-group()</c>, or null.
    /// </summary>
    Regex.IRegexIterator? CurrentRegexIterator { get; }

    /// <summary>
    /// The XSLT output state: zero when final, otherwise temporary, with the fingerprint of the
    /// instruction that made it so (such as <c>xsl:variable</c>), in which
    /// <c>xsl:result-document</c> isn't allowed (XTDE1480).
    /// </summary>
    int TemporaryOutputState { get; set; }

    /// <summary>The current output URI, for <c>current-output-uri()</c>; null in temporary output state.</summary>
    string? CurrentOutputUri { get; set; }

    /// <summary>The parameters passed to the current template, or null.</summary>
    Instruct.ParameterSet? LocalParameters { get; }

    /// <summary>The tunnel parameters passed to the current template, or null.</summary>
    Instruct.ParameterSet? TunnelParameters { get; }

    /// <summary>The component being evaluated, whose bindings resolve references to other components, or null.</summary>
    Component? CurrentComponent { get; }

    /// <summary>The current mode (XSLT), or null.</summary>
    Component.M? CurrentMode { get; }

    /// <summary>The current template rule (XSLT), or null: always null in a minor context.</summary>
    Trans.Rules.Rule? CurrentTemplateRule { get; }

    /// <summary>
    /// Copies the value of a parameter passed to the current template into a slot of the stack
    /// frame, if it was supplied.
    /// </summary>
    /// <param name="paramName">The parameter's name.</param>
    /// <param name="slotNumber">The slot.</param>
    /// <param name="isTunnel">Whether it's a tunnel parameter.</param>
    /// <returns><see cref="Instruct.ParameterSet.NotSupplied"/>, <see cref="Instruct.ParameterSet.Supplied"/>
    /// or <see cref="Instruct.ParameterSet.SuppliedAndChecked"/>.</returns>
    int UseLocalParameter(StructuredQName paramName, int slotNumber, bool isTunnel);

    /// <summary>The component bound to a binding slot of the current component.</summary>
    /// <param name="bindingSlot">The binding slot.</param>
    /// <returns>The component.</returns>
    Component? GetTargetComponent(int bindingSlot);

    /// <summary>
    /// The context stack, from the top-most frame down to where the query or transformation
    /// was invoked by the calling application. (Java <c>iterateStackFrames</c>, an
    /// <c>Iterator</c>.)
    /// </summary>
    /// <returns>The frames of a copy of the run-time call stack.</returns>
    IEnumerable<Trace.ContextStackFrame> IterateStackFrames();
}
