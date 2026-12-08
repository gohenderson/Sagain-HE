// New in the port: the generator of Java's java.util.Random (a 48-bit linear congruential
// generator, as its documentation specifies), so that a seed gives the numbers the Java gives.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Numerics;

/// <summary>
/// Java's <c>java.util.Random</c>: the same numbers for the same seed, as
/// <c>fn:random-number-generator</c> needs to give the Java's answers.
/// </summary>
public sealed class JavaRandom
{
    private const long Multiplier = 0x5DEECE66DL;
    private const long Addend = 0xBL;
    private const long Mask = (1L << 48) - 1;
    private const double DoubleUnit = 1.0 / (1L << 53);

    private long _seed;

    /// <summary>A generator with a seed.</summary>
    /// <param name="seed">The seed.</param>
    public JavaRandom(long seed)
    {
        _seed = (seed ^ Multiplier) & Mask;
    }

    private int Next(int bits)
    {
        _seed = unchecked((_seed * Multiplier) + Addend) & Mask;
        return (int)(_seed >>> (48 - bits));
    }

    /// <summary>The next double, at least 0 and less than 1 (Java <c>nextDouble()</c>).</summary>
    public double NextDouble() => (((long)Next(26) << 27) + Next(27)) * DoubleUnit;

    /// <summary>The next long (Java <c>nextLong()</c>).</summary>
    public long NextLong() => unchecked(((long)Next(32) << 32) + Next(32));

    /// <summary>The next int, at least 0 and less than a bound (Java <c>nextInt(int)</c>).</summary>
    /// <param name="bound">The bound, which must be positive.</param>
    /// <exception cref="ArgumentOutOfRangeException">The bound isn't positive.</exception>
    public int NextInt(int bound)
    {
        if (bound <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bound), "bound must be positive");
        }
        var r = Next(31);
        var m = bound - 1;
        if ((bound & m) == 0)
        {
            // a power of two
            return (int)((bound * (long)r) >> 31);
        }
        for (var u = r; unchecked(u - (r = u % bound) + m) < 0; u = Next(31))
        {
        }
        return r;
    }
}
