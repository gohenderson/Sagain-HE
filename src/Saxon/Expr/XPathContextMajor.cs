// Ported from net/sf/saxon/expr/XPathContextMajor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;

namespace Sagain.Expr;

/// <summary>
/// A dynamic context made where a new stack frame (or other state) starts. See
/// <see cref="IXPathContext"/>.
/// </summary>
/// <remarks>
/// Not ported: thread managers (<c>ThreadManager</c>,
/// <c>getThreadManager</c>, <c>createThreadManager</c>, <c>waitForChildThreads</c>:
/// multithreading, Saxon-EE), and <c>resetParameterValues</c>, which nothing in Saxon-HE calls
/// (tail calls use <see cref="RequestTailCall"/>).
/// The Java's constructor from an item and an executable makes an <c>XsltController</c> for a
/// stylesheet; here it always makes a <see cref="Sagain.Controller"/>.
/// </remarks>
internal class XPathContextMajor : XPathContextMinor
{
    /// <summary>A major context for a controller, with an empty stack frame.</summary>
    /// <param name="controller">The controller.</param>
    public XPathContextMajor(Controller controller)
    {
        Controller = controller ?? throw new ArgumentNullException(nameof(controller));
        StackFrame = StackFrame.Empty;
        Origin = controller;
    }

    /// <summary>
    /// A major context for evaluating an executable, with a context item (or none), at
    /// position 1 of 1.
    /// </summary>
    /// <param name="item">The context item, or null.</param>
    /// <param name="exec">The executable.</param>
    public XPathContextMajor(IItem? item, Executable exec)
    {
        if (exec is null)
        {
            throw new ArgumentNullException(nameof(exec));
        }
        var controller = exec is PreparedStylesheet
            ? new XsltController(exec.Configuration, exec)
            : new Controller(exec.Configuration, exec);
        Controller = controller;
        if (item is not null)
        {
            var it = SequenceTool.FocusTracker(SingletonIterator.MakeIterator(item));
            it.Next();
            CurrentIterator = it;
            Last = 1;
        }
        Origin = controller;
    }

    private XPathContextMajor()
    {
    }

    /// <inheritdoc/>
    public override XPathContextMajor NewContext()
    {
        var c = new XPathContextMajor
        {
            Controller = Controller,
            CurrentIterator = CurrentIterator,
            Last = Last,
            Caller = this,
        };
        c.StackFrame = StackFrame;
        c._currentException = _currentException;
        c._errorReporter = _errorReporter;
        c._resourceResolver = _resourceResolver;
        c.CurrentOutputUri = CurrentOutputUri;
        c.TemporaryOutputState = TemporaryOutputState;
        c.CopyXsltState(this);
        return c;
    }

    /// <summary>A new major context from a minor one (and its major context).</summary>
    /// <param name="prev">The minor context.</param>
    public static XPathContextMajor NewContext(XPathContextMinor prev)
    {
        if (prev is null)
        {
            throw new ArgumentNullException(nameof(prev));
        }
        var p = prev.MajorContext;
        var c = new XPathContextMajor
        {
            Controller = p.Controller,
            CurrentIterator = prev.CurrentIterator,
            Caller = prev,
        };
        c.Last = prev.CachedLast;
        c.StackFrame = prev.StackFrame;
        c._currentException = p._currentException;
        c._errorReporter = p._errorReporter;
        c._resourceResolver = p._resourceResolver;
        c.CurrentOutputUri = prev.CurrentOutputUri;
        c.TemporaryOutputState = prev.TemporaryOutputState;
        c.CopyXsltState(p);
        return c;
    }

    /// <summary>A new major context from a minor one, with its own copy of the stack frame, for another thread.</summary>
    /// <param name="prev">The minor context.</param>
    public static XPathContextMajor NewThreadContext(XPathContextMinor prev)
    {
        var c = NewContext(prev);
        c.StackFrame = prev.StackFrame.Copy();
        return c;
    }

    private XPathException? _currentException;

    /// <inheritdoc/>
    public override XPathException? CurrentException => _currentException;

    /// <summary>Sets the error that a <c>catch</c> clause is handling. (Java <c>setCurrentException()</c>.)</summary>
    /// <param name="exception">The error.</param>
    public void SetCurrentException(XPathException exception) => _currentException = exception;

    private Lib.IResourceResolver? _resourceResolver;

    /// <inheritdoc/>
    public override Lib.IResourceResolver? ResourceResolver => _resourceResolver ?? Controller!.ResourceResolver;

    /// <summary>Sets the resource resolver for this context and the contexts made from it, or
    /// null for the controller's. (Java <c>setResourceResolver()</c>.)</summary>
    /// <param name="resolver">The resolver, or null.</param>
    public void SetResourceResolver(Lib.IResourceResolver? resolver) => _resourceResolver = resolver;

    private Lib.IErrorReporter? _errorReporter;

    /// <summary>Sets the error reporter for this context and the contexts made from it, or null
    /// for the controller's. (Java <c>setErrorReporter()</c>.)</summary>
    /// <param name="reporter">The error reporter, or null.</param>
    public void SetErrorReporter(Lib.IErrorReporter? reporter) => _errorReporter = reporter;

    /// <inheritdoc/>
    public override Lib.IErrorReporter ErrorReporter => _errorReporter ?? Controller!.ErrorReporter;

    /// <inheritdoc/>
    public override Sort.IGroupIterator? CurrentGroupIterator => _currentGroupIterator;

    /// <summary>Sets the iterator over the groups of the innermost <c>xsl:for-each-group</c>.</summary>
    /// <param name="iterator">The iterator.</param>
    public void SetCurrentGroupIterator(Sort.IGroupIterator? iterator) => _currentGroupIterator = iterator;

    /// <inheritdoc/>
    public override Sort.MergeGroupingIterator? CurrentMergeGroupIterator => _currentMergeGroupIterator;

    /// <summary>Sets the iterator over the groups of the innermost <c>xsl:merge</c>.</summary>
    /// <param name="iterator">The iterator.</param>
    public void SetCurrentMergeGroupIterator(Sort.MergeGroupingIterator? iterator) => _currentMergeGroupIterator = iterator;

    /// <inheritdoc/>
    public override Regex.IRegexIterator? CurrentRegexIterator => _currentRegexIterator;

    /// <summary>Sets the iterator over the substrings of the innermost <c>xsl:analyze-string</c>.</summary>
    /// <param name="iterator">The iterator.</param>
    public void SetCurrentRegexIterator(Regex.IRegexIterator? iterator) => _currentRegexIterator = iterator;

    /// <summary>
    /// Asks for the enclosing loop to repeat or stop (<c>xsl:next-iteration</c>, <c>xsl:break</c>),
    /// optionally overwriting the stack frame's first variables.
    /// </summary>
    /// <param name="targetFn">What asks.</param>
    /// <param name="variables">The new values of the first variables, or null.</param>
    public void RequestTailCall(ITailCallInfo targetFn, ISequence?[]? variables)
    {
        if (variables is not null)
        {
            if (variables.Length > StackFrame.Slots.Length)
            {
                StackFrame.Slots = (ISequence?[])variables.Clone();
            }
            else
            {
                Array.Copy(variables, 0, StackFrame.Slots, 0, variables.Length);
            }
        }
        _tailCallInfo = targetFn;
    }

    /// <summary>What asked for a tail call since this was last called, or null; the request is cleared.</summary>
    public ITailCallInfo? GetTailCallInfo()
    {
        var fn = _tailCallInfo;
        _tailCallInfo = null;
        return fn;
    }

    private ITailCallInfo? _tailCallInfo;

    /// <summary>The values of all the variables in the stack frame.</summary>
    public ISequence?[] GetAllVariableValues() => StackFrame.Slots;

    /// <summary>Overwrites all the variables in the stack frame.</summary>
    /// <param name="values">The new values.</param>
    public void ResetAllVariableValues(ISequence?[] values) => StackFrame.Slots = values;

    /// <summary>What created this context (a closure, the controller, and so on), for diagnostics.</summary>
    public IContextOriginator? Origin { get; set; }

    /// <summary>Starts a new stack frame with the given variables (extended to the slot manager's size).</summary>
    /// <param name="map">The slot manager, or null.</param>
    /// <param name="variables">The values.</param>
    /// <exception cref="InvalidOperationException">More values than the slot manager has slots.</exception>
    public void SetStackFrame(SlotManager? map, ISequence?[] variables)
    {
        if (variables is null)
        {
            throw new ArgumentNullException(nameof(variables));
        }
        StackFrame = new StackFrame(map, variables);
        if (map is not null && variables.Length != map.NumberOfVariables)
        {
            if (variables.Length > map.NumberOfVariables)
            {
                throw new InvalidOperationException(
                    "Attempting to set more local variables (" + variables.Length +
                    ") than the stackframe can accommodate (" + map.NumberOfVariables + ")");
            }
            var slots = new ISequence?[map.NumberOfVariables];
            Array.Copy(variables, slots, variables.Length);
            StackFrame.Slots = slots;
        }
    }

    /// <summary>
    /// Sets the slot manager of the stack frame, keeping the parameters' values and clearing
    /// the rest.
    /// </summary>
    /// <param name="map">The slot manager.</param>
    /// <param name="numberOfParams">How many slots, from the first, hold parameters.</param>
    public void ResetStackFrameMap(SlotManager map, int numberOfParams)
    {
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }
        StackFrame.StackFrameMap = map;
        if (StackFrame.Slots.Length != map.NumberOfVariables)
        {
            var v2 = new ISequence?[map.NumberOfVariables];
            Array.Copy(StackFrame.Slots, v2, numberOfParams);
            StackFrame.Slots = v2;
        }
        else
        {
            Array.Clear(StackFrame.Slots, numberOfParams, StackFrame.Slots.Length - numberOfParams);
        }
    }

    /// <summary>Makes a new, empty stack frame with room for a number of variables.</summary>
    /// <param name="map">The slot manager.</param>
    public void OpenStackFrame(SlotManager map)
    {
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }
        StackFrame = map.NumberOfVariables == 0
            ? StackFrame.Empty
            : new StackFrame(map, new ISequence?[map.NumberOfVariables]);
    }

    /// <summary>Makes a new, empty stack frame with room for a number of variables.</summary>
    /// <param name="numberOfVariables">The number of slots.</param>
    public void OpenStackFrame(int numberOfVariables) =>
        StackFrame = new StackFrame(new SlotManager(numberOfVariables), new ISequence?[numberOfVariables]);

    private Component.M? _currentMode;
    private Trans.Rules.Rule? _currentTemplate;
    private Component? _currentComponent;
    private Sort.IGroupIterator? _currentGroupIterator;
    private Sort.MergeGroupingIterator? _currentMergeGroupIterator;
    private Regex.IRegexIterator? _currentRegexIterator;
    private Instruct.ParameterSet? _localParameters;
    private Instruct.ParameterSet? _tunnelParameters;

    private void CopyXsltState(XPathContextMajor p)
    {
        _localParameters = p._localParameters;
        _tunnelParameters = p._tunnelParameters;
        _currentMode = p._currentMode;
        _currentTemplate = p._currentTemplate;
        _currentComponent = p._currentComponent;
        _currentGroupIterator = p._currentGroupIterator;
        _currentMergeGroupIterator = p._currentMergeGroupIterator;
        _currentRegexIterator = p._currentRegexIterator;
    }

    /// <inheritdoc/>
    public override Instruct.ParameterSet? LocalParameters => _localParameters ??= new Instruct.ParameterSet();

    /// <summary>Sets the parameters passed to the current template.</summary>
    /// <param name="localParameters">The parameters.</param>
    public void SetLocalParameters(Instruct.ParameterSet? localParameters) => _localParameters = localParameters;

    /// <inheritdoc/>
    public override Instruct.ParameterSet? TunnelParameters => _tunnelParameters;

    /// <summary>Sets the tunnel parameters passed to the current template.</summary>
    /// <param name="tunnelParameters">The tunnel parameters.</param>
    public void SetTunnelParameters(Instruct.ParameterSet? tunnelParameters) => _tunnelParameters = tunnelParameters;

    /// <inheritdoc/>
    /// <remarks>When no mode has been set, the unnamed mode of the controller's rule manager, if it has one.</remarks>
    public override Component.M? CurrentMode =>
        _currentMode ?? Controller?.RuleManager?.UnnamedMode.DeclaringComponent;

    /// <summary>Sets the current mode.</summary>
    /// <param name="mode">The mode's component.</param>
    public void SetCurrentMode(Component.M? mode) => _currentMode = mode;

    /// <inheritdoc/>
    public override Trans.Rules.Rule? CurrentTemplateRule => _currentTemplate;

    /// <summary>Sets the current template rule.</summary>
    /// <param name="rule">The rule.</param>
    public void SetCurrentTemplateRule(Trans.Rules.Rule? rule) => _currentTemplate = rule;

    /// <inheritdoc/>
    public override Component? CurrentComponent => _currentComponent;

    /// <summary>Sets the component being evaluated.</summary>
    /// <param name="component">The component.</param>
    public void SetCurrentComponent(Component? component) => _currentComponent = component;

    /// <inheritdoc/>
    public override int UseLocalParameter(StructuredQName paramName, int slotNumber, bool isTunnel)
    {
        var parameters = isTunnel ? TunnelParameters : _localParameters;
        if (parameters is null)
        {
            return Instruct.ParameterSet.NotSupplied;
        }
        var index = parameters.GetIndex(paramName);
        if (index < 0)
        {
            return Instruct.ParameterSet.NotSupplied;
        }
        StackFrame.Slots[slotNumber] = parameters.GetValue(index);
        return parameters.IsTypeChecked(index) ? Instruct.ParameterSet.SuppliedAndChecked : Instruct.ParameterSet.Supplied;
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">There is no current component.</exception>
    public override Component? GetTargetComponent(int bindingSlot) =>
        (_currentComponent ?? throw new InvalidOperationException("No current component")).ComponentBindings[bindingSlot].Target;
}
