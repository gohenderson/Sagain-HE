// Ported from net/sf/saxon/gizmo/JLine2Talker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Sagain.Gizmo;

/// <summary>
/// The talker Gizmo uses at the console: a line editor with the prompt <c>/&gt;</c>, a history
/// (the up and down arrows), and tab completion of Gizmo's keywords, the document's names and,
/// after <c>load</c>, <c>save</c>, <c>transform</c> and <c>schema</c>, file names.
/// </summary>
/// <remarks>
/// The Java (<c>JLine2Talker</c>) uses the JLine 2 library's <c>ConsoleReader</c>; the port
/// edits the line itself with <see cref="Console.ReadKey(bool)"/>, which is all Gizmo asks of
/// JLine. When the input is redirected it reads plain lines. The Java's <c>DEBUG</c> log, which
/// is off, isn't ported.
/// </remarks>
internal sealed class ConsoleTalker : ITalker
{
    private const string Prompt = "/>";
    private XPathCompleter? _completer;
    private readonly List<string> _history = [];

    /// <inheritdoc/>
    /// <exception cref="CommandExitException">The input has ended (the Java exits with code 0).</exception>
    public string Exchange(string? message)
    {
        if (!string.IsNullOrEmpty(message))
        {
            Console.WriteLine(message);
        }
        var @in = ReadLine();
        if (@in is null)
        {
            throw new CommandExitException(0);
        }
        return Serialize.JsonSerializer.JavaTrim(@in);
    }

    /// <inheritdoc/>
    public void SetAutoCompletion(IList<string> candidates) => _completer = new XPathCompleter(candidates);

    private string? ReadLine()
    {
        Console.Write(Prompt);
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }
        var line = new StringBuilder();
        var cursor = 0;
        var historyIndex = _history.Count;
        while (true)
        {
            var key = Console.ReadKey(true);
            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    Console.WriteLine();
                    var result = line.ToString();
                    if (result.Length != 0)
                    {
                        _history.Add(result);
                    }
                    return result;
                case ConsoleKey.Backspace when cursor > 0:
                    line.Remove(--cursor, 1);
                    break;
                case ConsoleKey.Delete when cursor < line.Length:
                    line.Remove(cursor, 1);
                    break;
                case ConsoleKey.LeftArrow when cursor > 0:
                    cursor--;
                    break;
                case ConsoleKey.RightArrow when cursor < line.Length:
                    cursor++;
                    break;
                case ConsoleKey.Home:
                    cursor = 0;
                    break;
                case ConsoleKey.End:
                    cursor = line.Length;
                    break;
                case ConsoleKey.UpArrow when historyIndex > 0:
                    line.Clear().Append(_history[--historyIndex]);
                    cursor = line.Length;
                    break;
                case ConsoleKey.DownArrow when historyIndex < _history.Count:
                    historyIndex++;
                    line.Clear().Append(historyIndex < _history.Count ? _history[historyIndex] : "");
                    cursor = line.Length;
                    break;
                case ConsoleKey.Tab:
                    cursor = Complete(line, cursor);
                    break;
                case ConsoleKey.D when key.Modifiers == ConsoleModifiers.Control && line.Length == 0:
                    Console.WriteLine();
                    return null;
                default:
                    if (!char.IsControl(key.KeyChar))
                    {
                        line.Insert(cursor++, key.KeyChar);
                    }
                    break;
            }
            Redraw(line, cursor);
        }
    }

    private static void Redraw(StringBuilder line, int cursor)
    {
        var text = line.ToString();
        Console.Write("\r" + Prompt + text + " \b");
        Console.Write(new string('\b', text.Length - cursor));
    }

    // As JLine's CandidateListCompletionHandler, with no space after a full completion (bug
    // 5253): one candidate replaces the word; several complete their common prefix and are listed.
    private int Complete(StringBuilder line, int cursor)
    {
        if (_completer is null)
        {
            return cursor;
        }
        var candidates = new List<string>();
        var buffer = line.ToString();
        var position = _completer.Complete(buffer, cursor, candidates);
        if (position < 0 || candidates.Count == 0)
        {
            return cursor;
        }
        string replacement;
        if (candidates.Count == 1)
        {
            replacement = candidates[0];
        }
        else
        {
            replacement = CommonPrefix(candidates);
            Console.WriteLine();
            Console.WriteLine(string.Join("  ", candidates));
        }
        if (replacement.Length < cursor - position)
        {
            return cursor;
        }
        line.Remove(position, cursor - position).Insert(position, replacement);
        return position + replacement.Length;
    }

    private static string CommonPrefix(List<string> candidates)
    {
        var prefix = candidates[0];
        foreach (var c in candidates)
        {
            var n = 0;
            while (n < prefix.Length && n < c.Length && prefix[n] == c[n])
            {
                n++;
            }
            prefix = prefix.Substring(0, n);
        }
        return prefix;
    }

    /// <summary>Completes a word of a Gizmo command: a file name after a command that takes
    /// one, otherwise a keyword or a name in the document.</summary>
    internal sealed class XPathCompleter
    {
        private readonly SortedSet<string> _strings;

        /// <summary>Creates the completer.</summary>
        /// <param name="candidates">The words it offers.</param>
        public XPathCompleter(IEnumerable<string> candidates)
        {
            _strings = new SortedSet<string>(candidates, StringComparer.Ordinal);
        }

        /// <summary>Finds the completions of the word before the cursor.</summary>
        /// <param name="buffer">The line.</param>
        /// <param name="cursor">The cursor's position in it.</param>
        /// <param name="candidates">Where the completions are added.</param>
        /// <returns>Where in the line the completions start, or -1 if there are none.</returns>
        public int Complete(string buffer, int cursor, List<string> candidates)
        {
            // Consider using a filename completer
            var space = buffer.IndexOf(' ');
            if (space > 0)
            {
                var command = buffer.Substring(0, space);
                if (command is "load" or "save" or "transform" or "schema")
                {
                    return CompleteFileName(buffer, space, candidates);
                }
            }
            var lastDelimiter = Math.Max(cursor - 1, 0);
            if (lastDelimiter > space)
            {
                while (lastDelimiter >= 0)
                {
                    var c = buffer[lastDelimiter];
                    if (char.IsLetter(c) || char.IsDigit(c) || c == '-' || c == '_' || c == '@' || c == '.' || c == ' ')
                    {
                        lastDelimiter--;
                    }
                    else
                    {
                        break;
                    }
                }
            }
            var currentWord = buffer.Substring(lastDelimiter + 1);
            foreach (var match in _strings)
            {
                if (string.CompareOrdinal(match, currentWord) < 0)
                {
                    continue;
                }
                if (!match.StartsWith(currentWord, StringComparison.Ordinal))
                {
                    break;
                }
                candidates.Add(match);
            }
            return candidates.Count == 0 ? -1 : lastDelimiter + 1;
        }

        // The Java's FileNameCompleter: the files in the directory of the name after the command.
        private static int CompleteFileName(string buffer, int space, List<string> candidates)
        {
            var separator = Path.DirectorySeparatorChar.ToString();
            if (separator == "\\")
            {
                buffer = buffer.Replace('/', '\\');
            }
            var translated = buffer.Substring(space + 1);
            var homeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            // Special character: ~ maps to the user's home directory
            if (translated.StartsWith("~" + separator, StringComparison.Ordinal))
            {
                translated = homeDir + translated.Substring(1);
            }
            else if (translated.StartsWith("~", StringComparison.Ordinal))
            {
                translated = Path.GetDirectoryName(Path.GetFullPath(homeDir)) ?? homeDir;
            }
            else if (!translated.Contains(separator, StringComparison.Ordinal) || !Path.IsPathRooted(translated))
            {
                translated = Environment.CurrentDirectory + separator + translated;
            }
            if (separator == "\\")
            {
                translated = translated.Replace('/', '\\');
            }
            var dir = translated.EndsWith(separator, StringComparison.Ordinal)
                ? translated
                : Path.GetDirectoryName(translated);
            var entries = dir is null || !Directory.Exists(dir) ? [] : Directory.GetFileSystemEntries(dir);
            Array.Sort(entries, StringComparer.Ordinal);
            var index = MatchFiles(buffer, translated, entries, candidates, separator);
            return index == 0 ? space + 1 : index;
        }

        // JLine 2's FileNameCompleter.matchFiles.
        private static int MatchFiles(string buffer, string translated, string[] entries, List<string> candidates, string separator)
        {
            var matches = 0;
            foreach (var entry in entries)
            {
                if (entry.StartsWith(translated, StringComparison.Ordinal))
                {
                    matches++;
                }
            }
            foreach (var entry in entries)
            {
                if (entry.StartsWith(translated, StringComparison.Ordinal))
                {
                    candidates.Add(Path.GetFileName(entry) + (matches == 1 && Directory.Exists(entry) ? separator : " "));
                }
            }
            var index = buffer.LastIndexOf(separator, StringComparison.Ordinal);
            return index + separator.Length;
        }
    }
}
