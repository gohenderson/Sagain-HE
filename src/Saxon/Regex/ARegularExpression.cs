// Ported from net/sf/saxon/regex/ARegularExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Iter;

namespace Sagain.Regex;

/// <summary>
/// A regular expression compiled by Saxon's own engine, which implements the XSD and XPath
/// rules exactly (Java: <c>ARegularExpression</c>).
/// </summary>
internal sealed class ARegularExpression : IRegularExpression
{
    private readonly UnicodeString _rawPattern;
    private readonly REProgram _regex;

    /// <summary>
    /// Compiles a regular expression with its flags, for a language such as <c>"XP31"</c> or
    /// <c>"XP31/XSD11"</c>, adding any warnings to a list (if given), with the backtracking
    /// limit of a configuration (if given).
    /// </summary>
    /// <exception cref="XPathException">The flags (FORX0001) or the regular expression (FORX0002) are invalid.</exception>
    public ARegularExpression(UnicodeString pattern, string flags, string hostLanguage, IList<string>? warnings, Configuration? config)
    {
        Flags = flags ?? throw new ArgumentNullException(nameof(flags));
        REFlags reFlags;
        try
        {
            reFlags = new REFlags(flags, hostLanguage);
        }
        catch (RESyntaxException err)
        {
            throw new XPathException(err.Message, "FORX0001");
        }
        try
        {
            _rawPattern = pattern ?? throw new ArgumentNullException(nameof(pattern));
            var comp2 = new RECompiler();
            comp2.SetFlags(reFlags);
            _regex = comp2.Compile(_rawPattern);
            if (warnings is not null)
            {
                foreach (var w in comp2.GetWarnings())
                {
                    warnings.Add(w);
                }
            }
            if (config is not null)
            {
                _regex.BacktrackingLimit = config.RegexBacktrackingLimit;
            }
        }
        catch (RESyntaxException err)
        {
            throw new XPathException(err.Message, "FORX0002");
        }
    }

    /// <summary>Compiles a regular expression under XPath 3.1's rules.</summary>
    /// <exception cref="ArgumentException">The regular expression or its flags are invalid.</exception>
    public static ARegularExpression Compile(string pattern, string flags) =>
        Compile(StringTool.FromCharSequence(pattern ?? throw new ArgumentNullException(nameof(pattern))), flags);

    /// <summary>Compiles a regular expression under XPath 3.1's rules.</summary>
    /// <exception cref="ArgumentException">The regular expression or its flags are invalid.</exception>
    public static ARegularExpression Compile(UnicodeString pattern, string flags)
    {
        try
        {
            return new ARegularExpression(pattern, flags, "XP31", null, null);
        }
        catch (XPathException e)
        {
            throw new ArgumentException(e.Message, nameof(pattern), e);
        }
    }

    /// <inheritdoc/>
    public bool Matches(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (input.IsEmpty && _regex.IsNullable())
        {
            return true;
        }
        var matcher = new REMatcher(_regex);
        return matcher.IsAnchoredMatch(input.Tidy());
    }

    /// <inheritdoc/>
    public bool ContainsMatch(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var matcher = new REMatcher(_regex);
        return matcher.Match(input.Tidy(), 0);
    }

    /// <inheritdoc/>
    public IAtomicIterator Tokenize(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        return _regex.Flags.IsAllowsXPath40Extensions
            ? new ATokenIterator40(input.Tidy(), new REMatcher(_regex))
            : new ATokenIterator(input.Tidy(), new REMatcher(_regex));
    }

    /// <inheritdoc/>
    public IRegexIterator Analyze(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        return new ARegexIterator(input.Tidy(), _rawPattern, new REMatcher(_regex));
    }

    /// <inheritdoc/>
    public UnicodeString Replace(UnicodeString input, UnicodeString replacement)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var matcher = new REMatcher(_regex);
        try
        {
            return matcher.Replace(input.Tidy(), replacement);
        }
        catch (RESyntaxException err)
        {
            throw new XPathException(err.Message, "FORX0004");
        }
    }

    /// <inheritdoc/>
    public UnicodeString ReplaceWith(UnicodeString input, Func<UnicodeString, UnicodeString[], UnicodeString> replacement)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var matcher = new REMatcher(_regex);
        try
        {
            return matcher.ReplaceWith(input.Tidy(), replacement);
        }
        catch (RESyntaxException err)
        {
            throw new XPathException(err.Message, "FORX0004");
        }
    }

    /// <inheritdoc/>
    public string Flags { get; }

    /// <summary>False: this is Saxon's engine.</summary>
    public bool IsPlatformNative => false;
}
