// Ported from net/sf/saxon/expr/parser/ExpressionTool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Expr.Parser;

/// <summary>Helpers for working with expressions.</summary>
/// <remarks>
/// Only the effective boolean value is ported so far (<see cref="EffectiveBooleanValue(ISequenceIterator)"/>,
/// <see cref="EffectiveBooleanValue(IItem)"/> and <see cref="EbvError(string)"/>); the rest
/// needs expressions (<c>expr</c>).
/// </remarks>
public static class ExpressionTool
{
    /// <summary>
    /// The effective boolean value of a sequence, read from an iterator: false for an empty
    /// sequence, true if it starts with a node, and for a single boolean, string or number its
    /// value, non-empty or non-zero (and not NaN). Anything else is an error.
    /// </summary>
    /// <exception cref="XPathException">The sequence has no effective boolean value (FORG0006).</exception>
    public static bool EffectiveBooleanValue(ISequenceIterator iterator)
    {
        if (iterator is null)
        {
            throw new ArgumentNullException(nameof(iterator));
        }
        var first = iterator.Next();
        if (first is null)
        {
            return false;
        }
        switch (first.Genre)
        {
            case Genre.XNode:
            case Genre.JNode:
                iterator.Dispose();
                return true;
            case Genre.Atomic:
                if (first is BooleanValue b)
                {
                    if (iterator.Next() is not null)
                    {
                        iterator.Dispose();
                        EbvError("a sequence of two or more items starting with a boolean");
                    }
                    iterator.Dispose();
                    return b.BoolValue;
                }
                else if (first is StringValue s)
                {
                    if (iterator.Next() is not null)
                    {
                        iterator.Dispose();
                        EbvError("a sequence of two or more items starting with a string ('" + first.StringValue + "')");
                    }
                    return !s.IsEmpty;
                }
                else if (first is NumericValue n)
                {
                    if (iterator.Next() is not null)
                    {
                        iterator.Dispose();
                        EbvError("a sequence of two or more items starting with a numeric value (" + first.StringValue + ")");
                    }
                    return n.CompareTo(0) != 0 && !n.IsNaN;
                }
                else
                {
                    iterator.Dispose();
                    EbvError("a sequence starting with an atomic value of type " + ((AtomicValue)first).ItemType.Description);
                    return false;
                }
            case Genre.Array:
                iterator.Dispose();
                EbvError("a sequence starting with an array item (" + first.ToShortString() + ")");
                return false;
            case Genre.Map:
                iterator.Dispose();
                EbvError("a sequence starting with a map (" + first.ToShortString() + ")");
                return false;
            case Genre.Function:
                iterator.Dispose();
                EbvError("a sequence starting with a function (" + first.ToShortString() + ")");
                return false;
            case Genre.External:
                if (iterator.Next() is not null)
                {
                    iterator.Dispose();
                    EbvError("a sequence of two or more items starting with an external object value");
                }
                return true;
        }
        EbvError("a sequence starting with an item of unknown kind");
        return false;
    }

    /// <summary>The effective boolean value of a single item, or false for null.</summary>
    /// <exception cref="XPathException">The item has no effective boolean value (FORG0006).</exception>
    public static bool EffectiveBooleanValue(IItem? item)
    {
        if (item is null)
        {
            return false;
        }
        // The Java tests for a NodeInfo; nodes aren't ported yet, and every NodeInfo is an XNode.
        if (item.Genre == Genre.XNode)
        {
            return true;
        }
        if (item is AtomicValue av)
        {
            if (item is BooleanValue b)
            {
                return b.BoolValue;
            }
            if (item is StringValue s)
            {
                return !s.IsEmpty;
            }
            if (item is NumericValue n)
            {
                return n.CompareTo(0) != 0 && !n.IsNaN;
            }
            if (item.Genre == Genre.External)
            {
                return true;
            }
            EbvError("an atomic value of type " + av.PrimitiveType.DisplayName);
            return false;
        }
        // The Java shows the genre's enum name: MAP, FUNCTION and so on.
        EbvError(item.Genre.ToString().ToUpperInvariant());
        return false;
    }

    /// <summary>Throws the error for a value that has no effective boolean value.</summary>
    /// <exception cref="XPathException">Always: FORG0006, a type error.</exception>
    public static void EbvError(string reason) =>
        throw new XPathException("Effective boolean value is not defined for " + reason)
            .WithErrorCode("FORG0006")
            .AsTypeError();
}
