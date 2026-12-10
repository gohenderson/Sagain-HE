// Ported from net/sf/saxon/CommandExitException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon;

/// <summary>
/// Thrown by <see cref="Cmd.Transform"/> and <see cref="Cmd.Query"/> to end the command with an exit
/// code; <c>Execute</c> catches it and exits the process with that code. It is a
/// <see cref="Api.CommandExitException"/>, so code written for SaxonCS can catch that.
/// </summary>
public class CommandExitException : Api.CommandExitException
{
    /// <summary>Creates the exception with exit code 1.</summary>
    public CommandExitException()
    {
    }

    /// <summary>Creates the exception with an exit code.</summary>
    /// <param name="code">The exit code.</param>
    public CommandExitException(int code)
        : base(code, "")
    {
    }

    /// <summary>Creates the exception with an exit code and a message.</summary>
    /// <param name="code">The exit code.</param>
    /// <param name="message">The message.</param>
    public CommandExitException(int code, string message)
        : base(code, message)
    {
    }

    /// <summary>Creates the exception with exit code 1 and a message.</summary>
    /// <param name="message">The message.</param>
    public CommandExitException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with exit code 1, a message and a cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public CommandExitException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
