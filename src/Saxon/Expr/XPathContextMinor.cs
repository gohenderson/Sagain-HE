// Ported from net/sf/saxon/expr/XPathContextMinor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A dynamic context made where only the focus changes; the rest of the state is its major
/// context's. See <see cref="IXPathContext"/>.
/// </summary>
/// <remarks>
/// Not ported: thread managers
/// (<c>trackFocusMultithreaded</c>, <c>getThreadManager</c>, <c>waitForChildThreads</c>:
/// multithreading, Saxon-EE). The Java's cached <c>last()</c>, a <c>LastValue</c>, is an
/// <c>int?</c> here (Java override not needed: <c>LastValue</c>, a nullable int does it).
/// </remarks>
internal class XPathContextMinor : IXPathContext
{
    private Controller? _controller;
    private IFocusIterator? _currentIterator;
    private int? _last;
    private string? _currentDestination = "";
    private int _temporaryOutputState;

    /// <summary>An empty minor context, for subclasses.</summary>
    protected XPathContextMinor()
    {
    }

    /// <summary>The cached context size, or null if not known yet.</summary>
    protected int? Last
    {
        get => _last;
        set => _last = value;
    }

    /// <summary>The cached context size, for <see cref="XPathContextMajor.NewContext(XPathContextMinor)"/>.</summary>
    internal int? CachedLast => _last;

    private StackFrame _stackFrame = StackFrame.Empty;

    /// <inheritdoc/>
    public virtual XPathContextMajor NewContext() => XPathContextMajor.NewContext(this);

    /// <inheritdoc/>
    public virtual XPathContextMinor NewMinorContext() => new()
    {
        _controller = _controller,
        Caller = this,
        _currentIterator = _currentIterator,
        _last = _last,
        _stackFrame = _stackFrame,
        _currentDestination = _currentDestination,
        _temporaryOutputState = _temporaryOutputState,
    };

    /// <inheritdoc/>
    public int TemporaryOutputState
    {
        get => _temporaryOutputState;
        set => _temporaryOutputState = value;
    }

    /// <inheritdoc/>
    public string? CurrentOutputUri
    {
        get => _currentDestination;
        set => _currentDestination = value;
    }

    /// <inheritdoc/>
    public IXPathContext? Caller { get; set; }

    /// <inheritdoc/>
    public XPathContextMajor NewCleanContext()
    {
        var c = new XPathContextMajor(Controller ?? throw new InvalidOperationException("No controller"));
        c.Caller = this;
        return c;
    }

    /// <inheritdoc/>
    public Controller? Controller
    {
        get => _controller;
        protected set => _controller = value;
    }

    /// <inheritdoc/>
    public Configuration Configuration =>
        (_controller ?? throw new InvalidOperationException("No controller")).Configuration;

    /// <inheritdoc/>
    public NamePool NamePool => Configuration.NamePool;

    /// <inheritdoc/>
    public XPathContextMajor MajorContext
    {
        get
        {
            IXPathContext? c = this;
            while (c is not null and not XPathContextMajor)
            {
                c = c.Caller;
            }
            return (XPathContextMajor?)c ?? throw new InvalidOperationException("No major context");
        }
    }

    /// <inheritdoc/>
    public IFocusIterator? CurrentIterator
    {
        get => _currentIterator;
        set
        {
            _currentIterator = value;
            _last = null;
        }
    }

    /// <inheritdoc/>
    public IFocusIterator TrackFocus(ISequenceIterator iter)
    {
        var fit = (_controller ?? throw new InvalidOperationException("No controller")).MakeFocusTracker(iter, false);
        CurrentIterator = fit;
        return fit;
    }

    /// <inheritdoc/>
    public IItem? ContextItem => _currentIterator?.Current;

    /// <inheritdoc/>
    public int GetLast()
    {
        if (_currentIterator is null)
        {
            throw new XPathException("The context item is absent, so last() is undefined")
                .WithXPathContext(this)
                .WithErrorCode("XPDY0002");
        }
        if (_last is { } l)
        {
            return l;
        }
        var length = _currentIterator.GetLength();
        _last = length;
        return length;
    }

    /// <inheritdoc/>
    public bool IsAtLast()
    {
        if (_currentIterator is null)
        {
            throw new XPathException("Cannot evaluate position()=last() because there is no context item", "XPDY0002");
        }
        if (_currentIterator is ILookaheadIterator { SupportsHasNext: true } la)
        {
            return !la.HasNext;
        }
        return _currentIterator.Position == GetLast();
    }

    /// <inheritdoc/>
    public StackFrame StackFrame
    {
        get => _stackFrame;
        protected set => _stackFrame = value;
    }

    /// <summary>Replaces the immutable empty stack frame with a mutable one.</summary>
    public void MakeStackFrameMutable()
    {
        if (ReferenceEquals(_stackFrame, StackFrame.Empty))
        {
            _stackFrame = new StackFrame(null, []);
        }
    }

    /// <inheritdoc/>
    public ISequence? EvaluateLocalVariable(int slotNumber) => _stackFrame.Slots[slotNumber];

    /// <inheritdoc/>
    public void SetLocalVariable(int slotNumber, ISequence value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        value = value.MakeRepeatable();
        if (slotNumber < 0 || slotNumber >= _stackFrame.Slots.Length)
        {
            throw new InvalidOperationException(slotNumber == -999
                ? "Internal error: Cannot set local variable: no slot allocated"
                : "Internal error: Cannot set local variable (slot " + slotNumber + " of " + _stackFrame.Slots.Length + ")");
        }
        _stackFrame.Slots[slotNumber] = value;
    }

    /// <inheritdoc/>
    public DateTimeValue CurrentDateTime =>
        (_controller ?? throw new NoDynamicContextException("No controller")).CurrentDateTime;

    /// <inheritdoc/>
    public int ImplicitTimezone =>
        (_controller ?? throw new NoDynamicContextException("No controller")).ImplicitTimezone;

    /// <inheritdoc/>
    public virtual XPathException? CurrentException => Caller?.CurrentException;

    /// <inheritdoc/>
    public virtual Lib.IResourceResolver? ResourceResolver =>
        Caller is not null ? Caller.ResourceResolver : _controller?.ResourceResolver;

    /// <inheritdoc/>
    public virtual Lib.IErrorReporter ErrorReporter => Caller!.ErrorReporter;

    /// <inheritdoc/>
    public virtual Sort.IGroupIterator? CurrentGroupIterator => MajorContext.CurrentGroupIterator;

    /// <inheritdoc/>
    public virtual Regex.IRegexIterator? CurrentRegexIterator => MajorContext.CurrentRegexIterator;

    /// <inheritdoc/>
    public virtual Sort.MergeGroupingIterator? CurrentMergeGroupIterator => MajorContext.CurrentMergeGroupIterator;

    /// <inheritdoc/>
    public virtual Instruct.ParameterSet? LocalParameters => MajorContext.LocalParameters;

    /// <inheritdoc/>
    public virtual Instruct.ParameterSet? TunnelParameters => MajorContext.TunnelParameters;

    /// <inheritdoc/>
    public virtual Component? CurrentComponent => Caller?.CurrentComponent;

    /// <inheritdoc/>
    public virtual Component.M? CurrentMode => MajorContext.CurrentMode;

    /// <inheritdoc/>
    public virtual Trans.Rules.Rule? CurrentTemplateRule => null;

    /// <inheritdoc/>
    public virtual int UseLocalParameter(StructuredQName paramName, int slotNumber, bool isTunnel) =>
        MajorContext.UseLocalParameter(paramName, slotNumber, isTunnel);

    /// <inheritdoc/>
    public virtual Component? GetTargetComponent(int bindingSlot) => MajorContext.GetTargetComponent(bindingSlot);

    /// <inheritdoc/>
    public IEnumerable<Trace.ContextStackFrame> IterateStackFrames()
    {
        using var frames = new Trace.ContextStackIterator(this);
        while (frames.MoveNext())
        {
            yield return frames.Current;
        }
    }
}
