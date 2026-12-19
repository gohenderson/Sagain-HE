// Ported from net/sf/saxon/gizmo/DefaultTalker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Gizmo;

/// <summary>
/// A talker that reads lines from a <see cref="TextReader"/> and writes messages to a
/// <see cref="TextWriter"/>: Gizmo uses it for a script (<c>-q:</c>) and the <c>call</c> command.
/// </summary>
internal class DefaultTalker : ITalker
{
    private readonly TextReader _in;
    private readonly TextWriter _output;

    /// <summary>A talker on the console's standard input and output.</summary>
    /// <remarks>
    /// Saxon bug (SAXON-BUGS.md, 152): the Java's constructor makes a second talker and drops it,
    /// leaving its own input and output null, so <see cref="Exchange"/> fails with a
    /// NullPointerException. The port uses the console.
    /// </remarks>
    public DefaultTalker()
        : this(Console.In, Console.Out)
    {
    }

    /// <summary>A talker on the given input and output.</summary>
    /// <param name="in">Where the answers are read.</param>
    /// <param name="out">Where the messages are written.</param>
    public DefaultTalker(TextReader @in, TextWriter @out)
    {
        _in = @in ?? throw new ArgumentNullException(nameof(@in));
        _output = @out ?? throw new ArgumentNullException(nameof(@out));
    }

    /// <inheritdoc/>
    public string Exchange(string? message)
    {
        if (!string.IsNullOrEmpty(message))
        {
            _output.WriteLine(message);
        }
        var response = _in.ReadLine();
        return response is null ? "" : Serialize.JsonSerializer.JavaTrim(response);
    }

    /// <inheritdoc/>
    public void SetAutoCompletion(IList<string> candidates)
    {
        // no action
    }
}
