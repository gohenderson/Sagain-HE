// Ported from net/sf/saxon/lib/Logger.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Lib;

/// <summary>Where messages go: warnings, errors, and the output of <c>fn:trace</c>.</summary>
/// <remarks>
/// Not ported: <c>asStreamResult</c>, which hands the logger to JAXP as a <c>StreamResult</c>.
/// <see cref="AsWriter"/> gives a <see cref="TextWriter"/> for the Java's <c>Writer</c>.
/// </remarks>
public abstract class Logger
{
    /// <summary>An informational message.</summary>
    public const int Info = 0;

    /// <summary>A warning.</summary>
    public const int Warning = 1;

    /// <summary>An error.</summary>
    public const int Error = 2;

    /// <summary>A fatal error.</summary>
    public const int Disaster = 3;

    /// <summary>Writes an informational message.</summary>
    /// <param name="message">The message.</param>
    public void LogInfo(string message) => Println(message, Info);

    /// <summary>Writes a warning.</summary>
    /// <param name="message">The message.</param>
    public void LogWarning(string message) => Println(message, Warning);

    /// <summary>Writes an error.</summary>
    /// <param name="message">The message.</param>
    public void LogError(string message) => Println(message, Error);

    /// <summary>Writes a fatal error.</summary>
    /// <param name="message">The message.</param>
    public void LogDisaster(string message) => Println(message, Disaster);

    /// <summary>Writes a message, as a line.</summary>
    /// <param name="message">The message.</param>
    /// <param name="severity">Its severity: <see cref="Info"/>, <see cref="Warning"/>, <see cref="Error"/> or <see cref="Disaster"/>.</param>
    public abstract void Println(string message, int severity);

    /// <summary>Closes the logger, if it needs closing.</summary>
    public virtual void Close()
    {
    }

    /// <summary>Whether the logger can show any Unicode character; false unless set.</summary>
    public bool IsUnicodeAware { get; set; }

    /// <summary>A writer that sends each line written to it to the logger as an informational message.</summary>
    /// <returns>The writer.</returns>
    public TextWriter AsWriter() => new LoggingWriter(this);

    private sealed class LoggingWriter(Logger logger) : TextWriter
    {
        private readonly StringBuilder _builder = new();

        public override Encoding Encoding => Encoding.Unicode;

        public override void Write(char value)
        {
            if (value == '\n')
            {
                logger.Println(_builder.ToString(), Info);
                _builder.Clear();
            }
            else
            {
                _builder.Append(value);
            }
        }

        public override void Flush()
        {
            if (_builder.Length > 0)
            {
                logger.Println(_builder.ToString(), Info);
                _builder.Clear();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Flush();
            }
            base.Dispose(disposing);
        }
    }
}
