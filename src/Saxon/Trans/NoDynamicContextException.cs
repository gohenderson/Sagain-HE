// Ported from net/sf/saxon/trans/NoDynamicContextException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trans;

/// <summary>
/// Evaluating something needed the dynamic context (the implicit timezone, say) while there
/// was none, as when an expression is evaluated at compile time.
/// </summary>
public class NoDynamicContextException : Exception
{
    /// <summary>An exception saying what was missing; the message starts "Dynamic context missing: ".</summary>
    public NoDynamicContextException(string message)
        : base("Dynamic context missing: " + message)
    {
    }

    /// <summary>An exception with no message (for .NET's exception conventions).</summary>
    public NoDynamicContextException()
    {
    }

    /// <summary>An exception with a message and a cause (for .NET's exception conventions).</summary>
    public NoDynamicContextException(string message, Exception innerException)
        : base("Dynamic context missing: " + message, innerException)
    {
    }
}
