// Ported from net/sf/saxon/om/AtomicCounter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>A counter that can be incremented atomically from several threads.</summary>
/// <remarks>
/// <see cref="GetAndIncrement"/> returns the value before the increment, as Java's
/// <c>AtomicLong.getAndIncrement</c> does. (Saxonica's transpiler hint for .NET returns the
/// value after it; the port keeps the Java's meaning.)
/// </remarks>
public class AtomicCounter
{
    private long _counter;

    /// <summary>A counter starting at a value.</summary>
    public AtomicCounter(int initialValue)
    {
        _counter = initialValue;
    }

    /// <summary>Increments the counter and returns its value before the increment.</summary>
    public long GetAndIncrement() => Interlocked.Increment(ref _counter) - 1L;

    /// <summary>Increments the counter and returns its value after the increment.</summary>
    public long IncrementAndGet() => GetAndIncrement() + 1L;

    /// <summary>The counter's current value.</summary>
    public long Value => Interlocked.Read(ref _counter);
}
