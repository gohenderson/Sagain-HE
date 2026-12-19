// Ported from net/sf/saxon/lib/StandardURIChecker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Lib;

/// <summary>Checks whether a string is a valid URI by Java's <c>java.net.URI</c> rules, trying it
/// again as an IRI converted to a URI. (Java <c>StandardURIChecker</c>.)</summary>
/// <remarks>The Java keeps a per-thread cache of the last 50 valid values; the port keeps a
/// per-thread set of up to 50, cleared when it fills. Only valid values are cached, so the
/// answers are the same.</remarks>
internal class StandardUriChecker : IUriChecker
{
    private const int CacheSize = 50;

    [ThreadStatic]
    private static HashSet<string>? _cache;

    /// <summary>The single instance.</summary>
    public static StandardUriChecker Instance { get; } = new();

    /// <summary>Creates a checker; subclasses can add checks.</summary>
    protected StandardUriChecker()
    {
    }

    /// <inheritdoc/>
    public bool IsValidUri(string value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var cache = _cache ??= new HashSet<string>(StringComparer.Ordinal);
        if (cache.Contains(value))
        {
            return true;
        }
        var sv = Whitespace.Trim(value);
        if (sv.Length == 0)
        {
            return true;
        }
        if (TryParse(sv) is { } uri && PassesAdditionalChecks(uri))
        {
            Remember(cache, value);
            return true;
        }
        sv = IriToUri.DoIriToUri(StringView.Of(sv).Tidy()).ToString();
        if (TryParse(sv) is { } uri2 && PassesAdditionalChecks(uri2))
        {
            Remember(cache, value);
            return true;
        }
        return false;
    }

    /// <summary>Extra checks a subclass can make on a URI that Java's parser accepts.</summary>
    internal virtual bool PassesAdditionalChecks(JavaUri uri) => true;

    private static JavaUri? TryParse(string s)
    {
        try
        {
            return new JavaUri(s);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static void Remember(HashSet<string> cache, string value)
    {
        if (cache.Count >= CacheSize)
        {
            cache.Clear();
        }
        cache.Add(value);
    }
}
