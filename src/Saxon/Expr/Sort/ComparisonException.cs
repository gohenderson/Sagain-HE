// Ported from net/sf/saxon/expr/sort/ComparisonException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;

namespace Sagain.Expr.Sort;

/// <summary>
/// Thrown when two values can't be compared, carrying the XPath error (in the Java, a
/// <c>ClassCastException</c>; here an <see cref="InvalidCastException"/>).
/// </summary>
internal class ComparisonException : InvalidCastException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="reason">The XPath error.</param>
    public ComparisonException(XPathException reason)
        : base((reason ?? throw new ArgumentNullException(nameof(reason))).Message, reason)
    {
        Reason = reason;
    }

    /// <summary>The XPath error.</summary>
    public XPathException Reason { get; }
}
