// Ported from net/sf/saxon/lib/StandardCollationURIResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Lib;

/// <summary>
/// The standard collation URI resolver: Saxon's own <c>http://saxon.sf.net/collation?…</c>
/// URIs and the XPath 3.1 UCA URIs <c>http://www.w3.org/2013/collation/UCA?…</c>.
/// </summary>
internal class StandardCollationUriResolver : ICollationUriResolver
{
    /// <summary>The single instance (Java: <c>getInstance()</c>).</summary>
    public static StandardCollationUriResolver Instance { get; } = new();

    private static readonly char[] QuerySeparators = { ';', '&' };

    /// <inheritdoc/>
    public virtual IStringCollator? Resolve(string collationUri, Configuration config)
    {
        if (collationUri is null)
        {
            throw new ArgumentNullException(nameof(collationUri));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (collationUri == "http://saxon.sf.net/collation")
        {
            return CollationFactory.MakeCollation(config, collationUri, new Dictionary<string, string>());
        }
        if (collationUri.StartsWith("http://saxon.sf.net/collation?", StringComparison.Ordinal))
        {
            var props = new Dictionary<string, string>(StringComparer.Ordinal);
            var query = RawQuery(collationUri) ?? "";
            foreach (var param in query.Split(QuerySeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = param.IndexOf('=');
                if (eq > 0 && eq < param.Length - 1)
                {
                    props[param.Substring(0, eq)] = AnyUriValue.Decode(param.Substring(eq + 1));
                }
            }
            return CollationFactory.MakeCollation(config, collationUri, props);
        }
        if (collationUri.StartsWith("http://www.w3.org/2013/collation/UCA", StringComparison.Ordinal))
        {
            // Java's makeUcaCollator never gives null (an unsupported fallback=no is an error),
            // so its fallback to a Saxon collation here is never reached.
            var uca = new UcaCollator(collationUri);
            return uca.Properties.TryGetValue("numeric", out var numeric) && numeric == "yes"
                ? new AlphanumericCollator(uca)
                : uca;
        }
        return null;
    }

    private static string? RawQuery(string uri)
    {
        try
        {
            return new JavaUri(uri).Query;
        }
        catch (FormatException e)
        {
            throw new XPathException(e);
        }
    }
}
