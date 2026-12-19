// Ported from net/sf/saxon/expr/flwor/WindowClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>
/// The push-mode tuple stream of a sliding or tumbling window clause: for each incoming tuple,
/// reads the sequence, opening and closing windows as the start and end conditions say, and
/// passes on one tuple for each window, in order of their start positions.
/// </summary>
/// <param name="outputter">The outputter.</param>
/// <param name="destination">The next clause's stream.</param>
/// <param name="windowClause">The clause.</param>
internal sealed class WindowClausePush(IOutputter outputter, TuplePush destination, WindowClause windowClause) : TuplePush(outputter)
{
    private List<WindowClause.Window> _currentWindows = [];

    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context)
    {
        _currentWindows = [];
        var autoClose = windowClause.IsTumblingWindow && windowClause.EndCondition is null;
        IItem? previousPrevious;
        IItem? previous = null;
        IItem? current = null;
        IItem? next = null;
        var position = -1;
        var iter = windowClause.Sequence.Iterate(context);
        var finished = false;
        while (!finished)
        {
            previousPrevious = previous;
            previous = current;
            current = next;
            next = iter.Next();
            if (next is null)
            {
                finished = true;
                // but still complete this time round the loop
            }
            position++;
            if (position > 0)
            {
                if ((windowClause.IsSlidingWindow || _currentWindows.Count == 0 || autoClose) &&
                    windowClause.MatchesStart(previous, current, next, position, context))
                {
                    if (autoClose && _currentWindows.Count > 0)
                    {
                        // automatically end the previous window
                        var w = _currentWindows[0];
                        w.EndItem = previous;
                        w.EndPreviousItem = previousPrevious;
                        w.EndNextItem = current;
                        w.EndPosition = position - 1;
                        Despatch(w, context);
                        _currentWindows.Clear();
                    }
                    _currentWindows.Add(new WindowClause.Window
                    {
                        StartPosition = position,
                        StartItem = current,
                        StartPreviousItem = previous,
                        StartNextItem = next,
                    });
                }
                foreach (var active in _currentWindows)
                {
                    if (!active.IsFinished)
                    {
                        active.Contents.Add(current!);
                    }
                }
                if (windowClause.EndCondition is not null)
                {
                    var removals = new List<WindowClause.Window>();
                    foreach (var w in _currentWindows)
                    {
                        if (!w.IsFinished && windowClause.MatchesEnd(w, previous, current, next, position, context))
                        {
                            w.EndItem = current;
                            w.EndPreviousItem = previous;
                            w.EndNextItem = next;
                            w.EndPosition = position;
                            Despatch(w, context);
                            if (w.IsDespatched)
                            {
                                removals.Add(w);
                            }
                        }
                    }
                    foreach (var w in removals)
                    {
                        _currentWindows.Remove(w);
                    }
                }
            }
        }
        // on completion, first discard windows that aren't finished and don't auto-close
        if (!windowClause.IsIncludeUnclosedWindows)
        {
            for (var i = _currentWindows.Count - 1; i >= 0; i--)
            {
                if (!_currentWindows[i].IsFinished)
                {
                    _currentWindows.RemoveAt(i);
                }
            }
        }
        // now despatch any remaining windows that are finished or that auto-close
        foreach (var w in new List<WindowClause.Window>(_currentWindows))
        {
            if (w.IsFinished)
            {
                if (!w.IsDespatched)
                {
                    Despatch(w, context);
                }
            }
            else if (windowClause.IsIncludeUnclosedWindows)
            {
                w.EndItem = current;
                w.EndPreviousItem = previous;
                w.EndNextItem = null;
                w.EndPosition = position;
                Despatch(w, context);
            }
        }
    }

    // In ordered mode, windows go out in order of their start positions, not their end
    // positions, so a window isn't despatched yet while an unfinished window started earlier.
    private void Despatch(WindowClause.Window w, IXPathContext context)
    {
        windowClause.CheckWindowContents(w);
        while (true)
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
                // if the earliest window is unfinished, we can't do anything yet
                return;
            }
            // As in WindowClausePull, a window not yet checked is checked before it goes out
            // (SAXON-BUGS.md, 68).
            if (!earliestWindow.IsChecked)
            {
                windowClause.CheckWindowContents(earliestWindow);
            }
            windowClause.SetVariable(WindowClause.WindowVar, SequenceExtent.MakeSequenceExtent(earliestWindow.Contents), context);
            windowClause.SetVariable(WindowClause.StartItem, WindowClause.MakeValue(earliestWindow.StartItem), context);
            windowClause.SetVariable(WindowClause.StartItemPosition, Int64Value.MakeIntegerValue(earliestWindow.StartPosition), context);
            windowClause.SetVariable(WindowClause.StartNextItem, WindowClause.MakeValue(earliestWindow.StartNextItem), context);
            windowClause.SetVariable(WindowClause.StartPreviousItem, WindowClause.MakeValue(earliestWindow.StartPreviousItem), context);
            windowClause.SetVariable(WindowClause.EndItem, WindowClause.MakeValue(earliestWindow.EndItem), context);
            windowClause.SetVariable(WindowClause.EndItemPosition, Int64Value.MakeIntegerValue(earliestWindow.EndPosition), context);
            windowClause.SetVariable(WindowClause.EndNextItem, WindowClause.MakeValue(earliestWindow.EndNextItem), context);
            windowClause.SetVariable(WindowClause.EndPreviousItem, WindowClause.MakeValue(earliestWindow.EndPreviousItem), context);
            destination.ProcessTuple(context);
            earliestWindow.IsDespatched = true;
        }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        _currentWindows = [];
        destination.Close();
    }
}
