// Ported from net/sf/saxon/event/CopyNamespaceSensitiveException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;

namespace Sagain.Event;

/// <summary>
/// Thrown when a node with a QName or NOTATION type annotation is copied, keeping its type,
/// without its namespaces: the copy's value would lose its meaning. The caller adds the
/// error code its language uses. (Java <c>CopyNamespaceSensitiveException</c>.)
/// </summary>
internal class CopyNamespaceSensitiveException : XPathException
{
    /// <summary>An exception with a message.</summary>
    /// <param name="message">The message.</param>
    public CopyNamespaceSensitiveException(string message)
        : base(message)
    {
    }

    /// <summary>An exception with no message.</summary>
    public CopyNamespaceSensitiveException()
    {
    }

    /// <summary>An exception with a message and a cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public CopyNamespaceSensitiveException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
