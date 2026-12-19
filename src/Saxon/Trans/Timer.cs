// Ported from net/sf/saxon/trans/Timer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics;
using Sagain.Functions;
using Sagain.Numerics;
using Sagain.Value;

namespace Sagain.Trans;

/// <summary>Shows how long something took, and how much memory is in use (for <c>-t</c>).</summary>
internal sealed class Timer
{
    private static readonly DayTimeDurationValue MilliSecond = new(BigDecimal.Parse("0.001"));
    private readonly long _start;
    private long _prev;

    /// <summary>Starts a timer.</summary>
    public Timer()
    {
        _start = NanoTime();
        _prev = _start;
    }

    /// <summary>The time from a high-resolution clock in nanoseconds (Java <c>System.nanoTime()</c>).</summary>
    public static long NanoTime() => (long)(Stopwatch.GetTimestamp() * (1e9 / Stopwatch.Frequency));

    /// <summary>A time in nanoseconds as text: milliseconds below a second, otherwise days, hours,
    /// minutes and seconds with the milliseconds after them.</summary>
    /// <param name="nanosecs">The time in nanoseconds.</param>
    public static string ShowExecutionTimeNano(long nanosecs)
    {
        var ms = JavaNumbers.DoubleToString(nanosecs / 1e6) + "ms";
        if (nanosecs < 1e9)
        {
            return ms;
        }
        try
        {
            var millisecs = nanosecs / 1e6;
            var d = MilliSecond.Multiply(millisecs);
            var days = ((NumericValue)d.GetComponent(AccessorComponent.Day)!).ToLong();
            var hours = ((NumericValue)d.GetComponent(AccessorComponent.Hours)!).ToLong();
            var minutes = ((NumericValue)d.GetComponent(AccessorComponent.Minutes)!).ToLong();
            var seconds = ((NumericValue)d.GetComponent(AccessorComponent.Seconds)!).ToBigDecimal();
            var fsb = new System.Text.StringBuilder(256);
            if (days > 0)
            {
                fsb.Append(days).Append("days ");
            }
            if (hours > 0)
            {
                fsb.Append(hours).Append("h ");
            }
            if (minutes > 0)
            {
                fsb.Append(minutes).Append("m ");
            }
            fsb.Append(seconds).Append('s');
            return fsb + " (" + ms + ")";
        }
        catch (XPathException)
        {
            return ms;
        }
    }

    /// <summary>The memory in use, in megabytes (the Java's is the JVM's heap; the port's is the
    /// managed heap's size).</summary>
    public static string ShowMemoryUsed() => "Memory used: " + (GC.GetTotalMemory(false) / 1_000_000) + "Mb";

    /// <summary>Writes the time since the last report to standard error.</summary>
    /// <param name="label">What the time is for.</param>
    public void Report(string label)
    {
        var time = NanoTime();
        Console.Error.WriteLine(label + " " + JavaNumbers.DoubleToString((time - _prev) / 1e6) + "ms");
        _prev = time;
    }

    /// <summary>Writes the time since the timer started to standard error.</summary>
    /// <param name="label">What the time is for.</param>
    public void ReportCumulative(string label)
    {
        var time = NanoTime();
        Console.Error.WriteLine(label + " " + JavaNumbers.DoubleToString((time - _start) / 1e6) + "ms");
        _prev = time;
    }
}
