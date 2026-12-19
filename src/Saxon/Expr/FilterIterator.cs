// Ported from net/sf/saxon/expr/FilterIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Delivers the items of a sequence that pass a predicate, evaluated with each item as the
/// context item; a numeric predicate value is compared with the item's position.
/// </summary>
internal class FilterIterator : ISequenceIterator
{
    private IFocusIterator _base;
    private readonly Expression _filter;
    private XPathContextMinor _filterContext;
    private readonly bool _isXPath40;

    /// <summary>Creates the iterator.</summary>
    /// <param name="base">The sequence to filter.</param>
    /// <param name="filter">The predicate.</param>
    /// <param name="context">The dynamic context.</param>
    public FilterIterator(ISequenceIterator @base, Expression filter, IXPathContext context)
    {
        _filter = filter ?? throw new ArgumentNullException(nameof(filter));
        _filterContext = (context ?? throw new ArgumentNullException(nameof(context))).NewMinorContext();
        _base = _filterContext.TrackFocus(@base);
        _isXPath40 = filter.RetainedStaticContext.PackageData.HostLanguageVersion >= 40;
    }

    /// <summary>Starts again on a new sequence (Java <c>setSequence</c>).</summary>
    /// <param name="base">The sequence to filter.</param>
    /// <param name="context">The dynamic context.</param>
    public void SetSequence(ISequenceIterator @base, IXPathContext context)
    {
        _filterContext = (context ?? throw new ArgumentNullException(nameof(context))).NewMinorContext();
        _base = _filterContext.TrackFocus(@base);
    }

    /// <inheritdoc/>
    public IItem? Next() => GetNextMatchingItem();

    /// <summary>The next item that passes the predicate, or null at the end.</summary>
    protected virtual IItem? GetNextMatchingItem()
    {
        IItem? next;
        while ((next = _base.Next()) is not null)
        {
            if (Matches())
            {
                return next;
            }
        }
        return null;
    }

    /// <summary>Whether the current item passes the predicate.</summary>
    protected virtual bool Matches()
    {
        var iterator = _filter.Iterate(_filterContext);
        return _isXPath40
            ? TestPredicateValue40(iterator, _base.Position, _filter)
            : TestPredicateValue(iterator, _base.Position, _filter);
    }

    /// <summary>
    /// Whether a predicate's value selects the item at a position: true for a node, a number
    /// equal to the position, or a value whose effective boolean value is true.
    /// </summary>
    /// <param name="iterator">The predicate's value.</param>
    /// <param name="position">The item's position.</param>
    /// <param name="filter">The predicate, for error messages, if known.</param>
    /// <exception cref="XPathException">The value has no effective boolean value (FORG0006).</exception>
    public static bool TestPredicateValue(ISequenceIterator iterator, long position, Expression? filter)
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
        if (first is INodeInfo)
        {
            iterator.Dispose();
            return true;
        }
        switch (first)
        {
            case BooleanValue b:
                if (iterator.Next() is not null)
                {
                    ExpressionTool.EbvError("a sequence of two or more items starting with a boolean", filter);
                }
                return b.BoolValue;
            case StringValue s:
                if (iterator.Next() is not null)
                {
                    ExpressionTool.EbvError("a sequence of two or more items starting with a string", filter);
                }
                return !s.IsEmpty;
            case Int64Value i:
                if (iterator.Next() is not null)
                {
                    ExpressionTool.EbvError("a sequence of two or more items starting with a numeric value", filter);
                }
                return i.ToLong() == position;
            case NumericValue n:
                if (iterator.Next() is not null)
                {
                    ExpressionTool.EbvError("a sequence of two or more items starting with a numeric value", filter);
                }
                return n.CompareTo(position) == 0;
            case AtomicValue a:
                ExpressionTool.EbvError("a sequence starting with an atomic value of type "
                                        + a.PrimitiveType.DisplayName + " (" + first.ToShortString() + ")", filter);
                return false;
            default:
                ExpressionTool.EbvError("a sequence starting with " + Err.DescribeGenre(first.Genre) +
                                        " (" + first.ToShortString() + ")", filter);
                return false;
        }
    }

    /// <summary>
    /// As <see cref="TestPredicateValue"/>, with XPath 4.0's rules: a sequence of numbers selects
    /// the item if any of them equals its position.
    /// </summary>
    /// <param name="iterator">The predicate's value.</param>
    /// <param name="position">The item's position.</param>
    /// <param name="filter">The predicate, for error messages, if known.</param>
    /// <exception cref="XPathException">The value has no effective boolean value (FORG0006), or numbers are followed by something else (XPTY0004).</exception>
    public static bool TestPredicateValue40(ISequenceIterator iterator, long position, Expression? filter)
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
        if (first is IGNode)
        {
            iterator.Dispose();
            return true;
        }
        if (first is NumericValue val)
        {
            while (true)
            {
                if (val.CompareTo(position) == 0)
                {
                    iterator.Dispose();
                    return true;
                }
                var next = iterator.Next();
                if (next is null)
                {
                    return false;
                }
                if (next is not NumericValue nv)
                {
                    throw new XPathException("If the first item in the predicate is numeric, "
                                             + "all following values must be numeric", "XPTY0004");
                }
                val = nv;
            }
        }
        switch (first)
        {
            case BooleanValue b:
                if (iterator.Next() is not null)
                {
                    ExpressionTool.EbvError("a sequence of two or more items starting with a boolean", filter);
                }
                return b.BoolValue;
            case StringValue s:
                if (iterator.Next() is not null)
                {
                    ExpressionTool.EbvError("a sequence of two or more items starting with a string", filter);
                }
                var result = !s.IsEmpty;
                iterator.Dispose();
                return result;
            case AtomicValue a:
                ExpressionTool.EbvError("a sequence starting with an atomic value of type "
                                        + a.PrimitiveType.DisplayName + " (" + first.ToShortString() + ")", filter);
                return false;
            default:
                ExpressionTool.EbvError("a sequence starting with " + Err.DescribeGenre(first.Genre) +
                                        " (" + first.ToShortString() + ")", filter);
                return false;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _base.Dispose();
        GC.SuppressFinalize(this);
    }
}
