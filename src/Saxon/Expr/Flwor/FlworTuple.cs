// Ported from net/sf/saxon/expr/flwor/FlworTuple.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Flwor;

/// <summary>
/// The values of a tuple's variables, saved by an <c>order by</c> or <c>group by</c> clause.
/// (The Java's is an item, an <c>ObjectValue</c>; nothing here treats it as one.)
/// </summary>
/// <typeparam name="T">The kind of value.</typeparam>
/// <param name="values">The values, in the order of the tuple expression's variables.</param>
public sealed class FlworTuple<T>(T?[] values)
    where T : class
{
    /// <summary>The values.</summary>
#pragma warning disable CA1819 // The tuple's own array, as in the Java.
    public T?[] Values { get; } = values;
#pragma warning restore CA1819
}
