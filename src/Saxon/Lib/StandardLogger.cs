// Ported from net/sf/saxon/lib/StandardLogger.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>A logger that writes messages, one a line, to a <see cref="TextWriter"/>: standard error unless set.</summary>
/// <remarks>
/// The Java's constructors for a <c>PrintStream</c>, <c>Writer</c> or <c>File</c> are one
/// <see cref="StandardLogger(TextWriter, bool)"/> here; <c>asStreamResult</c> isn't ported.
/// </remarks>
public class StandardLogger : Logger
{
    private readonly bool _mustClose;

    /// <summary>A logger that writes to standard error.</summary>
    public StandardLogger()
    {
        Writer = Console.Error;
    }

    /// <summary>A logger that writes to a writer.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="mustClose">Whether <see cref="Close"/> closes the writer (true for a file the logger opened).</param>
    public StandardLogger(TextWriter writer, bool mustClose = false)
    {
        Writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _mustClose = mustClose;
    }

    /// <summary>A logger that writes to a new file.</summary>
    /// <param name="fileName">The file's path.</param>
    /// <returns>The logger, which closes the file when it is closed.</returns>
    public static Logger MakeLogger(string fileName) => new StandardLogger(new StreamWriter(fileName), true);

    /// <summary>The writer the messages go to.</summary>
    public TextWriter Writer { get; set; }

    /// <summary>The least severity that is written; <see cref="Logger.Info"/> unless set.</summary>
    public int Threshold { get; set; } = Info;

    /// <inheritdoc/>
    public override void Println(string message, int severity)
    {
        if (severity >= Threshold)
        {
            Writer.Write(message + "\n");
            Writer.Flush();
        }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        if (_mustClose)
        {
            Writer.Dispose();
        }
    }
}
