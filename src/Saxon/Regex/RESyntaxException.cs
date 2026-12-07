// Ported from net/sf/saxon/regex/RESyntaxException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Regex;

/// <summary>A syntax error in a regular expression (or in a replacement string).</summary>
public class RESyntaxException : Exception
{
    /// <summary>An error with a message.</summary>
    public RESyntaxException(string message)
        : base(message)
    {
    }

    /// <summary>An error at a position in the regular expression.</summary>
    public RESyntaxException(string message, int offset)
        : base("Syntax error at char " + offset + " in regular expression: " + message)
    {
    }

    /// <summary>An error with no message.</summary>
    public RESyntaxException()
    {
    }

    /// <summary>An error with a message and a cause.</summary>
    public RESyntaxException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
