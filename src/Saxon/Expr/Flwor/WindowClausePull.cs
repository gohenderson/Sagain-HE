// Ported from net/sf/saxon/expr/flwor/WindowClausePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>The tuple stream of a <c>window</c> clause: one tuple for each window, in the order the windows start.</summary>
/// <param name="source">The stream of the clauses before it.</param>
/// <param name="windowClause">The clause.</param>
internal sealed class WindowClausePull(TuplePull source, WindowClause windowClause) : TuplePull
{
    private readonly List<WindowClause.Window> _currentWindows = [];
    private ISequenceIterator? _baseIterator;
    private bool _finished;
    private IItem? _previous;
    private IItem? _current;
    private IItem? _next;
    private int _position = -1;

    /// <inheritdoc/>
    public override bool NextTuple(IXPathContext context)
    {
        var earliest = LookForEarliest();
        if (earliest is not null)
        {
            ProcessWindow(earliest, context);
            return true;
        }
        if (_finished || _baseIterator is null)
        {
            if (source.NextTuple(context))
            {
                _baseIterator = windowClause.Sequence.Iterate(context);
                _finished = false;
                _previous = null;
                _position = -1;
                _current = null;
                _next = null;
            }
        }
        // The Java reads the empty base iterator when the clauses before give no tuples, and
        // throws NullPointerException; the port gives no tuples (SAXON-BUGS.md, 67).
        if (_baseIterator is null)
        {
            return false;
        }
        while (!_finished)
        {
            var autoClose = windowClause.IsTumblingWindow && windowClause.EndCondition is null;
            var oldPrevious = _previous;
            _previous = _current;
            _current = _next;
            _next = _baseIterator.Next();
            if (_next is null)
            {
                _finished = true;
            }
            _position++;
            if (_position > 0)
            {
                if ((windowClause.IsSlidingWindow || _currentWindows.Count == 0 || autoClose) &&
                    windowClause.MatchesStart(_previous, _current, _next, _position, context))
                {
                    if (autoClose && _currentWindows.Count > 0)
                    {
                        var w = _currentWindows[0];
                        w.EndItem = _previous;
                        w.EndPreviousItem = oldPrevious;
                        w.EndNextItem = _current;
                        w.EndPosition = _position - 1;
                        earliest = Despatch(w);
                        _currentWindows.Clear();
                    }
                    _currentWindows.Add(new WindowClause.Window
                    {
                        StartPosition = _position,
                        StartItem = _current,
                        StartPreviousItem = _previous,
                        StartNextItem = _next,
                    });
                }
                foreach (var active in _currentWindows)
                {
                    if (!active.IsFinished)
                    {
                        active.Contents.Add(_current!);
                    }
                }
                var explicitEndCondition = windowClause.EndCondition is not null;
                var implicitEndCondition = _finished && windowClause.IsIncludeUnclosedWindows;
                if (explicitEndCondition || implicitEndCondition)
                {
                    var removals = new List<WindowClause.Window>();
                    foreach (var w in _currentWindows)
                    {
                        if (!w.IsFinished &&
                            (implicitEndCondition || windowClause.MatchesEnd(w, _previous, _current, _next, _position, context)))
                        {
                            w.EndItem = _current;
                            w.EndPreviousItem = _previous;
                            w.EndNextItem = _next;
                            w.EndPosition = _position;
                            if (earliest is null)
                            {
                                earliest = Despatch(w);
                                if (w.IsDespatched)
                                {
                                    removals.Add(w);
                                }
                            }
                        }
                    }
                    foreach (var w in removals)
                    {
                        _currentWindows.Remove(w);
                    }
                }
                if (earliest is not null)
                {
                    ProcessWindow(earliest, context);
                    return true;
                }
            }
        }
        foreach (var w in _currentWindows)
        {
            if (w.IsFinished && !w.IsDespatched)
            {
                ProcessWindow(w, context);
                _currentWindows.Remove(w);
                return true;
            }
        }
        return false;
    }

    private WindowClause.Window? Despatch(WindowClause.Window w)
    {
        windowClause.CheckWindowContents(w);
        return LookForEarliest();
    }

    private WindowClause.Window? LookForEarliest()
    {
        var earliestStart = int.MaxValue;
        WindowClause.Window? earliestWindow = null;
        foreach (var u in _currentWindows)
        {
            if (u.StartPosition < earliestStart && !u.IsDespatched)
            {
                earliestStart = u.StartPosition;
                earliestWindow = u;
            }
        }
        if (earliestWindow is null || !earliestWindow.IsFinished)
        {
            return null;
        }
        earliestWindow.IsDespatched = true;
        return earliestWindow;
    }

    private void ProcessWindow(WindowClause.Window w, IXPathContext context)
    {
        // The Java checks a window's items only when the window is passed to Despatch, which
        // misses a window that ends in the same step as an earlier one, such as the last window
        // of (1, 'a') with "start when true()"; the port checks any window not yet checked
        // before giving it out (SAXON-BUGS.md, 68).
        if (!w.IsChecked)
        {
            windowClause.CheckWindowContents(w);
        }
        windowClause.SetVariable(WindowClause.WindowVar, SequenceExtent.MakeSequenceExtent(w.Contents), context);
        windowClause.SetVariable(WindowClause.StartItem, WindowClause.MakeValue(w.StartItem), context);
        windowClause.SetVariable(WindowClause.StartItemPosition, Int64Value.MakeIntegerValue(w.StartPosition), context);
        windowClause.SetVariable(WindowClause.StartNextItem, WindowClause.MakeValue(w.StartNextItem), context);
        windowClause.SetVariable(WindowClause.StartPreviousItem, WindowClause.MakeValue(w.StartPreviousItem), context);
        windowClause.SetVariable(WindowClause.EndItem, WindowClause.MakeValue(w.EndItem), context);
        windowClause.SetVariable(WindowClause.EndItemPosition, Int64Value.MakeIntegerValue(w.EndPosition), context);
        windowClause.SetVariable(WindowClause.EndNextItem, WindowClause.MakeValue(w.EndNextItem), context);
        windowClause.SetVariable(WindowClause.EndPreviousItem, WindowClause.MakeValue(w.EndPreviousItem), context);
        w.IsDespatched = true;
    }

    /// <inheritdoc/>
    public override void Close()
    {
        _baseIterator?.Dispose();
        source.Close();
    }
}
