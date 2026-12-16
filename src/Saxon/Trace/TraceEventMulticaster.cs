// Ported from net/sf/saxon/trace/TraceEventMulticaster.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Trace;

/// <summary>
/// Passes trace events on to two trace listeners; chains of these hold any number of listeners.
/// </summary>
/// <remarks>
/// <see cref="Checkpoint"/> and <see cref="Recover"/> aren't passed on, as in the Java, which
/// leaves them to the interface's defaults. The Java's <c>endRuleSearch</c> takes a
/// <c>SimpleMode</c>, so it overloads the interface's method rather than overriding it, and the
/// end of a rule search never reaches the listeners; the port passes it on (SAXON-BUGS.md, 108).
/// </remarks>
internal class TraceEventMulticaster : ITraceListener
{
    /// <summary>The first listener.</summary>
    protected ITraceListener A { get; }

    /// <summary>The second listener.</summary>
    protected ITraceListener B { get; }

    /// <summary>A multicaster for two listeners.</summary>
    /// <param name="a">The first listener.</param>
    /// <param name="b">The second listener.</param>
    protected TraceEventMulticaster(ITraceListener a, ITraceListener b)
    {
        A = a;
        B = b;
    }

    /// <inheritdoc/>
    public void SetOutputDestination(Logger stream)
    {
        A.SetOutputDestination(stream);
        B.SetOutputDestination(stream);
    }

    /// <summary>The chain without a listener.</summary>
    /// <param name="oldl">The listener to remove.</param>
    protected ITraceListener? Remove(ITraceListener oldl)
    {
        if (ReferenceEquals(oldl, A))
        {
            return B;
        }
        if (ReferenceEquals(oldl, B))
        {
            return A;
        }
        var a2 = RemoveInternal(A, oldl);
        var b2 = RemoveInternal(B, oldl);
        if (ReferenceEquals(a2, A) && ReferenceEquals(b2, B))
        {
            return this; // it's not here
        }
        return AddInternal(a2, b2);
    }

    /// <inheritdoc/>
    public void Open(Controller controller)
    {
        A.Open(controller);
        B.Open(controller);
    }

    /// <inheritdoc/>
    public void Close()
    {
        A.Close();
        B.Close();
    }

    /// <inheritdoc/>
    public void Enter(ITraceable instruction, IDictionary<string, object?> properties, IXPathContext context)
    {
        A.Enter(instruction, properties, context);
        B.Enter(instruction, properties, context);
    }

    /// <inheritdoc/>
    public void Leave(ITraceable instruction)
    {
        A.Leave(instruction);
        B.Leave(instruction);
    }

    /// <inheritdoc/>
    public void StartCurrentItem(IItem currentItem)
    {
        A.StartCurrentItem(currentItem);
        B.StartCurrentItem(currentItem);
    }

    /// <inheritdoc/>
    public void EndCurrentItem(IItem currentItem)
    {
        A.EndCurrentItem(currentItem);
        B.EndCurrentItem(currentItem);
    }

    /// <summary>Not passed on, as in the Java: null.</summary>
    public object? Checkpoint() => null;

    /// <summary>Not passed on, as in the Java: does nothing.</summary>
    /// <param name="checkpoint">The checkpoint.</param>
    /// <param name="err">The error.</param>
    public void Recover(object? checkpoint, XPathException err)
    {
    }

    /// <inheritdoc/>
    public void StartRuleSearch()
    {
        A.StartRuleSearch();
        B.StartRuleSearch();
    }

    /// <inheritdoc/>
    public void EndRuleSearch(object rule, Mode mode, IItem item)
    {
        A.EndRuleSearch(rule, mode, item);
        B.EndRuleSearch(rule, mode, item);
    }

    /// <summary>A listener that passes events to both, or either if the other is null.</summary>
    /// <param name="a">One listener, or null.</param>
    /// <param name="b">The other, or null.</param>
    public static ITraceListener? Add(ITraceListener? a, ITraceListener? b) => AddInternal(a, b);

    /// <summary>A chain without a listener.</summary>
    /// <param name="l">The chain, or null.</param>
    /// <param name="oldl">The listener to remove.</param>
    public static ITraceListener? Remove(ITraceListener? l, ITraceListener? oldl) => RemoveInternal(l, oldl);

    /// <summary>Joins two listeners (Java <c>addInternal</c>).</summary>
    /// <param name="a">One listener, or null.</param>
    /// <param name="b">The other, or null.</param>
    protected static ITraceListener? AddInternal(ITraceListener? a, ITraceListener? b)
    {
        if (a is null)
        {
            return b;
        }
        if (b is null)
        {
            return a;
        }
        return new TraceEventMulticaster(a, b);
    }

    /// <summary>Removes a listener from a chain (Java <c>removeInternal</c>).</summary>
    /// <param name="l">The chain, or null.</param>
    /// <param name="oldl">The listener to remove.</param>
    protected static ITraceListener? RemoveInternal(ITraceListener? l, ITraceListener? oldl)
    {
        if (ReferenceEquals(l, oldl) || l is null)
        {
            return null;
        }
        if (l is TraceEventMulticaster m)
        {
            return oldl is null ? m : m.Remove(oldl);
        }
        return l; // it's not here
    }
}
