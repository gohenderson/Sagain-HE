// Ported from net/sf/saxon/expr/sort/XPathComparable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Sort;

/// <summary>
/// A value that can be compared with others of the same kind by XPath's rules for
/// <c>lt</c>, <c>gt</c> and sorting. Comparing values of different kinds throws
/// <see cref="InvalidCastException"/>. (Java <c>XPathComparable</c>.)
/// </summary>
#pragma warning disable CA1040 // As in the Java: it marks values comparable by XPath's rules.
public interface IXPathComparable : IComparable<IXPathComparable>
#pragma warning restore CA1040
{
}
