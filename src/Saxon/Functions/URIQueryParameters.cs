// Ported from net/sf/saxon/functions/URIQueryParameters.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Om;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>
/// The query parameters of a collection URI, such as <c>?select=*.xml;recurse=yes</c>: which
/// files to take, how to parse them, and what to do when one can't be read. (Java
/// <c>URIQueryParameters</c>.)
/// </summary>
/// <remarks>
/// Each parameter is null when the URI doesn't give it (the Java's empty <c>Optional</c>).
/// Not ported: <c>parser</c>, which names a Java SAX parser class (it is ignored); and
/// <c>xinclude=yes</c> fails, as in Saxonica's .NET product, because the port's parser has no
/// XInclude. A <c>select</c> glob becomes a .NET regular expression where the Java makes a
/// <c>java.util.regex</c> one; the two agree on what a glob can contain.
/// </remarks>
internal class URIQueryParameters
{
    /// <summary>On error, fail.</summary>
    public const int OnErrorFail = 1;

    /// <summary>On error, warn and leave the resource out.</summary>
    public const int OnErrorWarning = 2;

    /// <summary>On error, leave the resource out.</summary>
    public const int OnErrorIgnore = 3;

    /// <summary>Reads the parameters of a query: <c>keyword=value</c> pairs, separated by
    /// <c>;</c> or <c>&amp;</c>. Unknown keywords and values are ignored.</summary>
    /// <param name="query">The query, or null.</param>
    /// <param name="config">The configuration, for regular expressions.</param>
    /// <exception cref="XPathException">A <c>select</c> or <c>match</c> pattern is invalid, or
    /// <c>xinclude=yes</c> is asked for.</exception>
    public URIQueryParameters(string? query, Configuration? config)
    {
        if (query is not null)
        {
            foreach (var tok in query.Split([';', '&'], StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = tok.IndexOf('=');
                if (eq > 0 && eq < tok.Length - 1)
                {
                    var keyword = tok.Substring(0, eq);
                    var value = tok.Substring(eq + 1);
                    ProcessParameter(config, keyword, value);
                }
            }
        }
    }

    private void ProcessParameter(Configuration? config, string keyword, string value)
    {
        switch (keyword)
        {
            case "select":
                FilenameFilter = MakeGlobFilter(value);
                break;
            case "match":
                var regex = new ARegularExpression(StringView.Tidy(value), "", "XP", new List<string>(), config);
                FilenameFilter = new RegexFilter(regex);
                break;
            case "recurse":
                Recurse = value == "yes";
                break;
            case "validation":
                var v = Lib.Validation.GetCode(value);
                if (v != Lib.Validation.Invalid)
                {
                    ValidationMode = v;
                }
                break;
            case "strip-space":
                switch (value)
                {
                    case "yes":
                        SpaceStrippingRule = AllElementsSpaceStrippingRule.Instance;
                        break;
                    case "ignorable":
                        SpaceStrippingRule = IgnorableSpaceStrippingRule.Instance;
                        break;
                    case "no":
                        SpaceStrippingRule = NoElementsSpaceStrippingRule.Instance;
                        break;
                }
                break;
            case "stable":
                if (value == "yes")
                {
                    Stable = true;
                }
                else if (value == "no")
                {
                    Stable = false;
                }
                break;
            case "metadata":
                if (value == "yes")
                {
                    MetaData = true;
                }
                else if (value == "no")
                {
                    MetaData = false;
                }
                break;
            case "xinclude":
                if (value == "yes")
                {
                    // Saxonica's .NET product refuses it too (CSharpReplaceBody).
                    throw new XPathException("XInclude is not supported by this port's XML parser");
                }
                if (value == "no")
                {
                    XInclude = false;
                }
                break;
            case "content-type":
                ContentType = value;
                break;
            case "on-error":
                switch (value)
                {
                    case "warning":
                        OnError = OnErrorWarning;
                        break;
                    case "ignore":
                        OnError = OnErrorIgnore;
                        break;
                    case "fail":
                        OnError = OnErrorFail;
                        break;
                }
                break;
                // "parser" names a Java SAX parser class (an Instantiator): not ported.
        }
    }

    /// <summary>Makes a filter for file names from a glob, where <c>*</c> is any characters and
    /// <c>?</c> one character (but the Java makes it <c>.?</c>, zero or one).</summary>
    /// <param name="value">The glob.</param>
    /// <exception cref="XPathException">The glob makes an invalid regular expression (FODC0004).</exception>
    public static RegexFilter MakeGlobFilter(string value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var tb = new StringBuilder(128);
        tb.Append('^');
        foreach (var c in value)
        {
            if (c == '.')
            {
                tb.Append('\\').Append('.');
            }
            else if (c == '*')
            {
                tb.Append('.').Append('*');
            }
            else if (c == '?')
            {
                tb.Append('.').Append('?');
            }
            else
            {
                tb.Append(c);
            }
        }
        tb.Append('$');
        try
        {
            CheckJavaRepetitions(tb.ToString());
            var regex = new System.Text.RegularExpressions.Regex(tb.ToString(),
                System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            return new RegexFilter(name => regex.IsMatch(name));
        }
        catch (ArgumentException)
        {
            throw new XPathException("Invalid glob " + value + " in collection URI", "FODC0004");
        }
    }

    // The Java compiles a glob with java.util.regex, where an unescaped "{" outside a character
    // class must start a repetition such as {2} or {1,3}; .NET takes any other "{" literally.
    private static void CheckJavaRepetitions(string pattern)
    {
        var inClass = false;
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '\\')
            {
                i++;
            }
            else if (c == '[')
            {
                inClass = true;
            }
            else if (c == ']')
            {
                inClass = false;
            }
            else if (c == '{' && !inClass
                && !System.Text.RegularExpressions.Regex.IsMatch(pattern.Substring(i), @"^\{[0-9]+(,[0-9]*)?\}"))
            {
                throw new ArgumentException("Illegal repetition near index " + i);
            }
        }
    }

    /// <summary>The space-stripping rule (<c>strip-space</c>), or null.</summary>
    public ISpaceStrippingRule? SpaceStrippingRule { get; private set; }

    /// <summary>The schema validation mode (<c>validation</c>), a <see cref="Lib.Validation"/> code, or null.</summary>
    public int? ValidationMode { get; private set; }

    /// <summary>The filter for file names (<c>select</c> or <c>match</c>), or null.</summary>
    public RegexFilter? FilenameFilter { get; private set; }

    /// <summary>Whether to look in subdirectories (<c>recurse</c>), or null.</summary>
    public bool? Recurse { get; private set; }

    /// <summary>What to do on error (<c>on-error</c>): one of the <c>OnError...</c> codes, or null.</summary>
    public int? OnError { get; private set; }

    /// <summary>Whether to process XInclude (<c>xinclude</c>), or null.</summary>
    public bool? XInclude { get; private set; }

    /// <summary>Whether to give maps of each resource's properties (<c>metadata</c>), or null.</summary>
    public bool? MetaData { get; private set; }

    /// <summary>The media type to read every resource as (<c>content-type</c>), or null.</summary>
    public string? ContentType { get; private set; }

    /// <summary>Whether the collection is stable (<c>stable</c>), or null.</summary>
    public bool? Stable { get; private set; }

    /// <summary>Parsing options from the parameters: stripping, validation and XInclude.</summary>
    /// <param name="config">The configuration.</param>
    public Lib.ParseOptions MakeParseOptions(Configuration config)
    {
        var options = new Lib.ParseOptions();
        if (SpaceStrippingRule is { } stripSpace)
        {
            options = options.WithSpaceStrippingRule(stripSpace);
        }
        if (ValidationMode is { } validation)
        {
            options = options.WithSchemaValidationMode(validation);
        }
        if (XInclude is { } xinclude)
        {
            options = options.WithXIncludeAware(xinclude);
        }
        return options;
    }

    /// <summary>
    /// A filter for file names: a directory is always accepted (so that it can be searched), and
    /// a file if its name matches. (Java <c>RegexFilter</c>, a <c>FilenameFilter</c>.)
    /// </summary>
#pragma warning disable CA1034 // A nested class, as in the Java
    public class RegexFilter
#pragma warning restore CA1034
    {
        private readonly Func<string, bool> _matches;

        /// <summary>A filter by an XPath regular expression.</summary>
        /// <param name="regex">The expression, which must match the whole name.</param>
        public RegexFilter(IRegularExpression regex)
        {
            if (regex is null)
            {
                throw new ArgumentNullException(nameof(regex));
            }
            _matches = name => regex.Matches(StringView.Tidy(name));
        }

        internal RegexFilter(Func<string, bool> matches)
        {
            _matches = matches;
        }

        /// <summary>Whether to take a file or directory (Java <c>accept(File, String)</c>).</summary>
        /// <param name="dir">The directory's path.</param>
        /// <param name="name">The name of the file or directory in it.</param>
        public bool Accept(string dir, string name) =>
            Directory.Exists(Path.Combine(dir, name)) || _matches(name);

        /// <summary>Whether a name matches.</summary>
        /// <param name="name">The name.</param>
        public bool Matches(string name) => _matches(name);
    }
}
