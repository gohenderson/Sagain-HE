// Ported from net/sf/saxon/tree/iter/RangeIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator over a range of integers with a step, such as <c>1 to 10</c>. (Java
/// <c>RangeIterator</c>.)
/// </summary>
internal abstract class RangeIterator : IGroundedIterator
{
    /// <inheritdoc/>
    public abstract IGroundedValue GetResidue();

    /// <summary>The first integer.</summary>
    public abstract IntegerValue First { get; }

    /// <summary>The last integer.</summary>
    public abstract IntegerValue Last { get; }

    /// <summary>The smallest integer.</summary>
    public abstract IntegerValue Min { get; }

    /// <summary>The largest integer.</summary>
    public abstract IntegerValue Max { get; }

    /// <summary>The step from one integer to the next (negative if descending).</summary>
    public abstract IntegerValue Step { get; }

    /// <inheritdoc/>
    public abstract bool IsActuallyGrounded { get; }

    /// <inheritdoc/>
    public abstract IGroundedValue Materialize();

    /// <summary>The next integer, or null at the end.</summary>
    public abstract IntegerValue? Next();

    IItem? ISequenceIterator.Next() => Next();

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }

    /// <summary>Whether the range has an integer equal to a number (by XPath's <c>eq</c>).</summary>
    public bool ContainsEq(NumericValue val)
    {
        if (val is null)
        {
            throw new ArgumentNullException(nameof(val));
        }
        IntegerValue intVal;
        if (val is IntegerValue iv)
        {
            intVal = iv;
        }
        else
        {
            if (!val.IsWholeNumber)
            {
                return false;
            }
            var result = Converter.NumericToInteger.Instance.Convert(val);
            if (result is ValidationFailure)
            {
                return false;
            }
            intVal = (IntegerValue)result.AsAtomic();
        }
        return intVal.CompareTo(Min) >= 0
               && intVal.CompareTo(Max) <= 0
               && intVal.Minus(First).Mod(Step).Equals(Int64Value.Zero);
    }
}
