// Ported from net/sf/saxon/type/SchemaException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Trans;

namespace Sagain.Type;

/// <summary>An error in a schema.</summary>
internal class SchemaException : XPathException
{
    /// <summary>An error with a message.</summary>
    public SchemaException(string message)
        : base(message)
    {
    }

    /// <summary>An error with a message, at a location in the schema.</summary>
    /// <param name="message">The message.</param>
    /// <param name="locator">Where the error is, or null.</param>
    public SchemaException(string message, ILocation? locator)
        : base(message, null, locator)
    {
    }

    /// <summary>An error caused by another exception.</summary>
    public SchemaException(Exception innerException)
        : base(innerException)
    {
    }

    /// <summary>An error with a message, caused by another exception.</summary>
    public SchemaException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>An error with no message (for .NET's exception conventions).</summary>
    public SchemaException()
    {
    }
}
