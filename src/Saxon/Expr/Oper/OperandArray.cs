// Ported from net/sf/saxon/expr/oper/OperandArray.java (Saxon-HE 13.1).
// Copyright (c) 2013-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Oper;

/// <summary>
/// The Java's utility method on an operand array. The operand array itself isn't ported: an
/// expression keeps its operands in an <see cref="Operand"/> array.
/// </summary>
internal static class OperandArray
{
    /// <summary>Whether every element of an array satisfies a condition.</summary>
    /// <param name="args">The array.</param>
    /// <param name="condition">The condition.</param>
    /// <typeparam name="T">The type of the items in the array.</typeparam>
    /// <returns>True if the condition is true for every item in the array.</returns>
    public static bool Every<T>(T[] args, Predicate<T> condition)
    {
        foreach (var arg in args)
        {
            if (!condition(arg))
            {
                return false;
            }
        }
        return true;
    }
}
