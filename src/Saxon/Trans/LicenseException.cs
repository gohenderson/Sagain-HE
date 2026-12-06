// Ported from net/sf/saxon/trans/LicenseException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trans;

/// <summary>
/// Thrown when a feature needs a Saxon edition or licence that isn't available. In Saxon-HE
/// this is any Saxon-PE or Saxon-EE feature, such as XPath 4.0 syntax.
/// </summary>
/// <remarks>The reason codes are constants here; the Java's are too.</remarks>
public class LicenseException : Exception
{
    /// <summary>The licence has expired.</summary>
    public const int Expired = 1;

    /// <summary>The licence is invalid.</summary>
    public const int Invalid = 2;

    /// <summary>No licence was found.</summary>
    public const int NotFound = 3;

    /// <summary>The licence doesn't cover the feature.</summary>
    public const int WrongFeatures = 4;

    /// <summary>The licence file can't be read.</summary>
    public const int CannotRead = 5;

    /// <summary>The configuration is the wrong edition for the feature.</summary>
    public const int WrongConfiguration = 6;

    /// <summary>Creates the exception.</summary>
    public LicenseException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    public LicenseException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public LicenseException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="reason">Why, one of the constants such as <see cref="WrongConfiguration"/>.</param>
    public LicenseException(string message, int reason)
        : base(message)
    {
        Reason = reason;
    }

    /// <summary>Why the feature isn't available, one of the constants such as <see cref="WrongConfiguration"/>.</summary>
    public int Reason { get; set; }
}
