// Ported from net/sf/saxon/om/NamePool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// Thrown when a limit of the name pool's design is exceeded, such as more than 2^20 names.
/// (Java <c>NamePool.NamePoolLimitException</c>, a nested class there.)
/// </summary>
public class NamePoolLimitException : Exception
{
    /// <summary>An exception with a message.</summary>
    public NamePoolLimitException(string message)
        : base(message)
    {
    }

    /// <summary>An exception with no message (for .NET's exception conventions).</summary>
    public NamePoolLimitException()
    {
    }

    /// <summary>An exception with a message and a cause (for .NET's exception conventions).</summary>
    public NamePoolLimitException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
