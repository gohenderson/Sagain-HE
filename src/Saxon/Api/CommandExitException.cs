// New in the port: SaxonCS's Saxon.Api.CommandExitException, the base of the engine's Sagain.CommandExitException.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>
/// Ends a command (<c>Transform</c> or <c>Query</c>) with an exit code. The engine throws
/// <see cref="Sagain.CommandExitException"/>, which is one of these.
/// </summary>
public class CommandExitException : Exception
{
    /// <summary>Creates the exception with exit code 1.</summary>
    public CommandExitException()
        : this(1, "")
    {
    }

    /// <summary>Creates the exception with exit code 1 and a message.</summary>
    /// <param name="message">The message.</param>
    public CommandExitException(string message)
        : this(1, message)
    {
    }

    /// <summary>Creates the exception with exit code 1, a message and a cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public CommandExitException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = 1;
    }

    /// <summary>Creates the exception with an exit code and a message.</summary>
    /// <param name="code">The exit code.</param>
    /// <param name="message">The message.</param>
    public CommandExitException(int code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>The exit code.</summary>
    public int Code { get; protected set; }

    /// <summary>The exit code: <see cref="Code"/>.</summary>
#pragma warning disable IDE1006, CA1024 // Named as in SaxonCS
    public int getCode() => Code;
#pragma warning restore IDE1006, CA1024
}
