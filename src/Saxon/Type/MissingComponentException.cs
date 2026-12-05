// Ported from net/sf/saxon/type/MissingComponentException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>A schema component that is referred to isn't in the schema.</summary>
public abstract class MissingComponentException : Exception
{
    /// <summary>An exception naming the missing component.</summary>
    protected MissingComponentException(string reference)
        : base(reference)
    {
    }

    /// <summary>An exception with no message (for .NET's exception conventions).</summary>
    protected MissingComponentException()
    {
    }

    /// <summary>An exception with a message and a cause (for .NET's exception conventions).</summary>
    protected MissingComponentException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
