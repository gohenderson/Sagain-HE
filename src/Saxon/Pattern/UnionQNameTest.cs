// Ported from net/sf/saxon/pattern/UnionQNameTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Om;
using Sagain.Pattern.QName;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>
/// A name test that's the union of others: a name passes if it passes any of them, as in
/// XPath 4.0's <c>element(a|b)</c>. (Java <c>UnionQNameTest</c>.)
/// </summary>
/// <remarks>
/// The tests are a set, as in the Java (a test equal to one already there isn't added). The
/// Java's <c>HashSet</c> lists them in an order that depends on their hash codes;
/// <see cref="Tests"/>, <see cref="ToString"/> and <see cref="ExportQNameTest"/> list them in
/// the order they were given instead, so the output is the same on every run.
/// </remarks>
internal sealed class UnionQNameTest : IQNameTest, IEquatable<UnionQNameTest>
{
    private readonly HashSet<IQNameTest> _set = [];
    private readonly List<IQNameTest> _ordered = [];

    /// <summary>The union of <paramref name="tests"/>.</summary>
    /// <param name="tests">The tests.</param>
    public UnionQNameTest(IEnumerable<IQNameTest> tests)
    {
        if (tests is null)
        {
            throw new ArgumentNullException(nameof(tests));
        }
        foreach (var test in tests)
        {
            if (_set.Add(test ?? throw new ArgumentException("A test is null", nameof(tests))))
            {
                _ordered.Add(test);
            }
        }
    }

    /// <summary>The union of <paramref name="tests"/>.</summary>
    /// <param name="tests">The tests.</param>
    public UnionQNameTest(params IQNameTest[] tests)
        : this((IEnumerable<IQNameTest>)tests)
    {
    }

    /// <summary>The tests, in the order they were given.</summary>
    public IReadOnlyCollection<IQNameTest> Tests => _ordered;

    /// <inheritdoc/>
    public bool Matches(StructuredQName qname)
    {
        foreach (var test in _ordered)
        {
            if (test.Matches(qname))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The tests' own descriptions, separated by <c>|</c>.</summary>
    public override string ToString()
    {
        var started = false;
        var fsb = new StringBuilder(256);
        foreach (var qt in _ordered)
        {
            if (started)
            {
                fsb.Append('|');
            }
            else
            {
                started = true;
            }
            fsb.Append(qt);
        }
        return fsb.ToString();
    }

    /// <summary>The tests' exported forms, separated by spaces.</summary>
    public string ExportQNameTest()
    {
        var builder = new StringBuilder();
        var first = true;
        foreach (var test in _ordered)
        {
            if (!first)
            {
                builder.Append(' ');
            }
            else
            {
                first = false;
            }
            builder.Append(test.ExportQNameTest());
        }
        return builder.ToString();
    }

    /// <inheritdoc/>
    public Affinity Relationship(IQNameTest other)
    {
        var rhs = other as UnionQNameTest ?? new UnionQNameTest(other);
        if (SamePredicates(this, rhs))
        {
            return Affinity.SameType;
        }
        if (AllSubsumed(rhs, this))
        {
            return Affinity.Subsumes;
        }
        if (AllSubsumed(this, rhs))
        {
            return Affinity.SubsumedBy;
        }
        if (AllDisjoint(this, rhs))
        {
            return Affinity.Disjoint;
        }
        return Affinity.Overlaps;
    }

    private static bool SamePredicates(UnionQNameTest lhs, UnionQNameTest rhs) => lhs.Equals(rhs);

    private static bool AllSubsumed(UnionQNameTest lhs, UnionQNameTest rhs)
    {
        foreach (var test1 in lhs._ordered)
        {
            var found = false;
            foreach (var test2 in rhs._ordered)
            {
                var a = test1.Relationship(test2);
                if (a is Affinity.SameType or Affinity.SubsumedBy)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                return false;
            }
        }
        return true;
    }

    private static bool AllDisjoint(UnionQNameTest lhs, UnionQNameTest rhs)
    {
        foreach (var test1 in lhs._ordered)
        {
            foreach (var test2 in rhs._ordered)
            {
                if (test1.Relationship(test2) != Affinity.Disjoint)
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>Whether <paramref name="obj"/> is a union of the same set of tests.</summary>
    public override bool Equals(object? obj) => Equals(obj as UnionQNameTest);

    /// <summary>Whether <paramref name="other"/> is a union of the same set of tests.</summary>
    public bool Equals(UnionQNameTest? other) =>
        other is not null && _set.Count == other._set.Count && _set.IsSupersetOf(other._set);

    /// <summary>A hash code from the tests' own, whatever their order.</summary>
    public override int GetHashCode()
    {
        var h = 0x57832abc + _set.Count;
        foreach (var t in _set)
        {
            h ^= t.GetHashCode();
        }
        return h;
    }
}
