// Ported from net/sf/saxon/lib/ProtocolRestrictor.java (Saxon-HE 13.1).
// Copyright (c) 2020-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// The rule of <see cref="Feature.AllowedProtocols"/>: the URI schemes that may be used to read
/// a resource, as a comma-separated list. (Java <c>ProtocolRestrictor</c>, which implements the
/// rules of JAXP's <c>XMLConstants.ACCESS_EXTERNAL_SCHEMA</c> and similar properties.)
/// </summary>
/// <remarks>
/// A protocol is the scheme of a URI, or for the JAR protocol <c>jar:</c> followed by the
/// scheme inside it (<c>jar:file</c>). The value <c>all</c> allows every protocol (the default);
/// the empty string allows none. Schemes are compared as written (<c>HTTP</c> doesn't allow
/// <c>http:</c>), except the scheme inside a <c>jar:</c> URI, which is compared ignoring case.
/// Not ported: <c>scheme</c> and <c>schemeSpecificPart</c>, helpers for Saxonica's C#
/// transpiler; the URI's properties are read directly.
/// </remarks>
internal sealed class ProtocolRestrictor
{
    private static readonly System.Text.RegularExpressions.Regex Separator = new(",\\s*", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private readonly Func<JavaUri, bool> _predicate;
    private readonly string _originalRule;

    /// <summary>Makes the rule from a list of allowed protocols.</summary>
    /// <param name="value">A comma-separated list of protocols, <c>all</c>, or the empty string.</param>
    public ProtocolRestrictor(string value)
    {
        _originalRule = value ?? throw new ArgumentNullException(nameof(value));
        value = value.Trim();
        if (value == "all")
        {
            _predicate = _ => true;
            return;
        }
        var permitted = new List<Func<JavaUri, bool>>();
        foreach (var token in JavaSplit(value))
        {
            if (token.StartsWith("jar:", StringComparison.Ordinal) && token.Length > 4)
            {
                var subScheme = token.Substring(4).ToLowerInvariant();
                permitted.Add(uri => uri.Scheme == "jar" &&
                                     (uri.SchemeSpecificPart ?? "").ToLowerInvariant()
                                     .StartsWith(subScheme, StringComparison.Ordinal));
            }
            else
            {
                permitted.Add(uri => token == uri.Scheme);
            }
        }
        _predicate = uri => permitted.Exists(p => p(uri));
    }

    /// <summary>Whether a URI may be read.</summary>
    /// <param name="uri">The URI.</param>
    /// <exception cref="ArgumentException">It isn't a valid URI (Java
    /// <c>URI.create</c>'s <c>IllegalArgumentException</c>).</exception>
    public bool Test(string uri) => Test(JavaUri.Create(uri ?? throw new ArgumentNullException(nameof(uri))));

    internal bool Test(JavaUri uri) => _predicate(uri);

    /// <summary>Whether this is the rule <c>all</c>, as written.</summary>
    internal bool AllowsAll => _originalRule == "all";

    /// <summary>The rule as it was given.</summary>
    public override string ToString() => _originalRule;

    /// <summary>A resource resolver that checks each URI against this rule before asking
    /// <paramref name="existing"/>.</summary>
    /// <param name="existing">The resolver asked when the URI is allowed, or null (then the
    /// result is null, and the next resolver in line is asked).</param>
    public IResourceResolver AsResourceResolver(IResourceResolver? existing) =>
        new RestrictedResourceResolver(this, existing);

    // Java's String.split: no match gives the whole string; trailing empty strings are dropped.
    private static List<string> JavaSplit(string value)
    {
        var parts = new List<string>(Separator.Split(value));
        if (parts.Count > 1)
        {
            while (parts.Count > 0 && parts[parts.Count - 1].Length == 0)
            {
                parts.RemoveAt(parts.Count - 1);
            }
        }
        return parts;
    }

    /// <summary>
    /// A resource resolver that refuses URIs that a <see cref="ProtocolRestrictor"/> doesn't
    /// allow. (Java <c>ProtocolRestrictor.RestrictedResourceResolver</c>.)
    /// </summary>
    /// <param name="restrictor">The rule.</param>
    /// <param name="next">The resolver asked when the URI is allowed, or null.</param>
    public sealed class RestrictedResourceResolver(ProtocolRestrictor restrictor, IResourceResolver? next)
        : IResourceResolver
    {
        private readonly ProtocolRestrictor _protocolRestrictor =
            restrictor ?? throw new ArgumentNullException(nameof(restrictor));
        private readonly IResourceResolver? _nextResolver = next;

        /// <summary>The rule.</summary>
        internal ProtocolRestrictor Restrictor => _protocolRestrictor;

        /// <summary>The resolver asked when the URI is allowed, or null.</summary>
        internal IResourceResolver? Next => _nextResolver;

        /// <inheritdoc/>
        /// <exception cref="XPathException">The URI's protocol isn't allowed.</exception>
        public Source? Resolve(ResourceRequest request)
        {
            if (request is null)
            {
                throw new ArgumentNullException(nameof(request));
            }
            if (_protocolRestrictor.Test(JavaUri.Create(request.Uri!)))
            {
                return _nextResolver?.Resolve(request);
            }
            throw new XPathException("Access to URI " + request.Uri + " has been prohibited");
        }
    }
}
