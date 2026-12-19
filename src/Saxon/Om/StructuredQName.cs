// Ported from net/sf/saxon/om/StructuredQName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>
/// An expanded QName with a prefix: prefix, namespace URI and local part. Two names are equal
/// if their namespace URIs and local parts are; the prefix only matters to
/// <see cref="IsIdentical"/>.
/// </summary>
internal class StructuredQName : IIdentityComparable, IEquatable<StructuredQName>
{
    private readonly string _local;
    private int _cachedHashCode = -1;

    /// <summary>Flag for <see cref="FromLexicalQName"/>: allow <c>Q{uri}local</c>.</summary>
    public const int Qul = 1;

    /// <summary>Flag for <see cref="FromLexicalQName"/>: allow <c>Q{uri}prefix:local</c> too.</summary>
    public const int Qupl = 2;

    /// <summary>A name from a prefix (null means ""), a namespace and a local part.</summary>
    public StructuredQName(string? prefix, NamespaceUri uri, string localName)
    {
        Prefix = prefix ?? string.Empty;
        NamespaceUri = uri ?? throw new ArgumentNullException(nameof(uri));
        _local = localName ?? throw new ArgumentNullException(nameof(localName));
    }

    /// <summary>A name from a prefix (null means ""), a namespace URI string and a local part.</summary>
    public StructuredQName(string? prefix, string? uri, string localName)
        : this(prefix, NamespaceUri.Of(uri), localName)
    {
    }

    /// <summary>
    /// A name from Clark notation, <c>{uri}local</c> (or <c>Q{uri}local</c>, or just
    /// <c>local</c> for no namespace). The prefix is "".
    /// </summary>
    /// <exception cref="ArgumentException">The name is malformed.</exception>
    public static StructuredQName FromClarkName(string expandedName)
    {
        if (expandedName is null)
        {
            throw new ArgumentNullException(nameof(expandedName));
        }
        string ns;
        string localName;
        if (expandedName.StartsWith("Q{", StringComparison.Ordinal))
        {
            expandedName = expandedName.Substring(1);
        }
        if (expandedName[0] == '{')
        {
            var closeBrace = expandedName.IndexOf('}');
            if (closeBrace < 0)
            {
                throw new ArgumentException("No closing '}' in Clark name");
            }
            ns = expandedName.Substring(1, closeBrace - 1);
            if (closeBrace == expandedName.Length)
            {
                throw new ArgumentException("Missing local part in Clark name");
            }
            localName = expandedName.Substring(closeBrace + 1);
        }
        else
        {
            ns = string.Empty;
            localName = expandedName;
        }
        return new StructuredQName(string.Empty, NamespaceUri.Of(ns), localName);
    }

    /// <summary>
    /// A name from a lexical QName (<c>prefix:local</c>), resolving the prefix with a namespace
    /// resolver. If <paramref name="format"/> isn't 0, an EQName (<c>Q{uri}local</c>) is allowed
    /// too, and with <see cref="Qupl"/> an EQName with a prefix.
    /// </summary>
    /// <exception cref="XPathException">The name isn't valid (FOCA0002) or its prefix isn't
    /// declared (FONS0004).</exception>
    public static StructuredQName FromLexicalQName(string lexicalName, bool useDefault, int format, INamespaceResolver resolver)
    {
        if (resolver is null)
        {
            throw new ArgumentNullException(nameof(resolver));
        }
        lexicalName = Whitespace.Trim(lexicalName);
        var len = lexicalName.Length;
        if (format != 0 && len >= 4 && lexicalName[0] == 'Q' && lexicalName[1] == '{')
        {
            var endBrace = lexicalName.IndexOf('}', 2);
            if (endBrace < 0)
            {
                throw new XPathException("Invalid EQName '" + lexicalName + "': closing brace not found", "FOCA0002");
            }
            if (endBrace == len - 1)
            {
                throw new XPathException("Invalid EQName '" + lexicalName + ": 'local part is missing", "FOCA0002");
            }
            var uri = lexicalName.Substring(2, endBrace - 2);
            if (uri.IndexOf('{') >= 0)
            {
                throw new XPathException("Namespace URI must not contain '{'", "FOCA0002");
            }
            var remainder = lexicalName.Substring(endBrace + 1);
            if ((format & Qupl) != 0)
            {
                var colon = remainder.IndexOf(':');
                if (colon < 0)
                {
                    if (!NameChecker.IsValidNCName(remainder))
                    {
                        throw new XPathException("Invalid QName local part '" + remainder + "'", "FOCA0002");
                    }
                    return new StructuredQName(string.Empty, NamespaceUri.Of(uri), remainder);
                }
                if (colon == 0)
                {
                    throw new XPathException("Invalid EQName: zero-length prefix", "FOCA0002");
                }
                if (colon == remainder.Length - 1)
                {
                    throw new XPathException("Invalid EQName: zero-length local part", "FOCA0002");
                }
                var prefix = remainder.Substring(0, colon);
                var local = remainder.Substring(colon + 1);
                if (!NameChecker.IsValidNCName(prefix))
                {
                    throw new XPathException("Invalid QName prefix '" + prefix + "'", "FOCA0002");
                }
                if (!NameChecker.IsValidNCName(local))
                {
                    throw new XPathException("Invalid QName local part '" + local + "'", "FOCA0002");
                }
                return new StructuredQName(prefix, NamespaceUri.Of(uri), local);
            }
            if (!NameChecker.IsValidNCName(remainder))
            {
                throw new XPathException("Invalid EQName: local part is not a valid NCName", "FOCA0002");
            }
            return new StructuredQName(string.Empty, NamespaceUri.Of(uri), remainder);
        }
        try
        {
            var parts = NameChecker.GetQNameParts(lexicalName);
            var uri = resolver.GetUriForPrefix(parts[0], useDefault);
            if (uri is null)
            {
                if (NameChecker.IsValidNCName(parts[0]))
                {
                    throw new XPathException("Namespace prefix '" + parts[0] + "' has not been declared", "FONS0004");
                }
                throw new XPathException("Invalid namespace prefix '" + parts[0] + "'", "FOCA0002");
            }
            return new StructuredQName(parts[0], uri, parts[1]);
        }
        catch (QNameException e)
        {
            throw new XPathException(e.Message, "FOCA0002");
        }
    }

    /// <summary>
    /// A name from an EQName (<c>Q{uri}local</c>), or a plain local name in no namespace. The
    /// prefix is "".
    /// </summary>
    /// <exception cref="ArgumentException">The EQName is malformed.</exception>
    public static StructuredQName FromEQName(string eqName)
    {
        eqName = Whitespace.Trim(eqName);
        if (eqName.StartsWith("Q{", StringComparison.Ordinal))
        {
            var endBrace = eqName.IndexOf('}');
            if (endBrace < 0)
            {
                throw new ArgumentException("Invalid EQName: closing brace not found");
            }
            if (endBrace == eqName.Length - 1)
            {
                throw new ArgumentException("Invalid EQName: local part is missing");
            }
            var uri = eqName.Substring(2, endBrace - 2);
            if (uri.IndexOf('{') >= 0)
            {
                throw new ArgumentException("Invalid EQName: open brace in URI part");
            }
            var local = eqName.Substring(endBrace + 1);
            return new StructuredQName(string.Empty, NamespaceUri.Of(uri), local);
        }
        return new StructuredQName(string.Empty, NamespaceUri.Null, eqName);
    }

    /// <summary>
    /// A name from an EQName as XPath 4.0 allows it, <c>Q{uri}local</c> or
    /// <c>Q{uri}prefix:local</c>, or a plain local name in no namespace.
    /// </summary>
    /// <exception cref="ArgumentException">The EQName is malformed.</exception>
    public static StructuredQName FromEQName40(string eqName)
    {
        eqName = Whitespace.Trim(eqName);
        if (eqName.StartsWith("Q{", StringComparison.Ordinal))
        {
            var endBrace = eqName.IndexOf('}');
            if (endBrace < 0)
            {
                throw new ArgumentException("Invalid EQName: closing brace not found");
            }
            if (endBrace == eqName.Length - 1)
            {
                throw new ArgumentException("Invalid EQName: local part is missing");
            }
            var uri = eqName.Substring(2, endBrace - 2);
            if (uri.IndexOf('{') >= 0)
            {
                throw new ArgumentException("Invalid EQName: open brace in URI part");
            }
            var remainder = eqName.Substring(endBrace + 1);
            var colon = remainder.IndexOf(':');
            if (colon < 0)
            {
                return new StructuredQName(string.Empty, NamespaceUri.Of(uri), remainder);
            }
            if (colon == 0)
            {
                throw new ArgumentException("Invalid EQName: zero-length prefix");
            }
            if (colon == remainder.Length - 1)
            {
                throw new ArgumentException("Invalid EQName: zero-length local part");
            }
            return new StructuredQName(remainder.Substring(0, colon), NamespaceUri.Of(uri), remainder.Substring(colon + 1));
        }
        return new StructuredQName(string.Empty, NamespaceUri.Null, eqName);
    }

    /// <summary>The prefix, or "" if there is none.</summary>
    public string Prefix { get; }

    /// <summary>The namespace URI (<see cref="Om.NamespaceUri.Null"/> for no namespace).</summary>
    public NamespaceUri NamespaceUri { get; }

    /// <summary>The namespace URI as a string, "" for no namespace (Java <c>getURI()</c>).</summary>
    public string Uri => NamespaceUri.ToString();

    /// <summary>Whether the name is in a given namespace.</summary>
    public bool HasUri(NamespaceUri uri) => ReferenceEquals(NamespaceUri, uri);

    /// <summary>The local part.</summary>
    public string LocalPart => _local;

    /// <summary>The name as a lexical QName, <c>prefix:local</c> or <c>local</c>.</summary>
    public string DisplayName => Prefix.Length == 0 ? _local : Prefix + ":" + _local;

    /// <summary>The name in Clark notation, <c>{uri}local</c>, or <c>local</c> in no namespace.</summary>
    public string ClarkName => NamespaceUri == NamespaceUri.Null ? _local : "{" + NamespaceUri + "}" + _local;

    /// <summary>The name as an EQName, <c>Q{uri}local</c> (<c>Q{}local</c> in no namespace).</summary>
    public string EQName => NamespaceUri == NamespaceUri.Null ? "Q{}" + _local : "Q{" + NamespaceUri + "}" + _local;

    /// <summary>The binding of this name's prefix to its namespace URI.</summary>
    public NamespaceBinding NamespaceBinding => new(Prefix, NamespaceUri);

    /// <summary>The display name, <c>prefix:local</c>.</summary>
    public override string ToString() => DisplayName;

    /// <summary>Whether two names have the same namespace URI and local part (the prefix doesn't matter).</summary>
    public override bool Equals(object? obj) => Equals(obj as StructuredQName);

    /// <summary>Whether two names have the same namespace URI and local part (the prefix doesn't matter).</summary>
    public bool Equals(StructuredQName? other) =>
        ReferenceEquals(this, other)
        || (other is not null && _local == other._local && ReferenceEquals(NamespaceUri, other.NamespaceUri));

    /// <summary>A hash code from the namespace URI and the local part.</summary>
    public override int GetHashCode()
    {
        if (_cachedHashCode == -1)
        {
            _cachedHashCode = ComputeHashCode(NamespaceUri, _local);
        }
        return _cachedHashCode;
    }

    /// <summary>The hash code a name with this namespace and local part has.</summary>
    public static int ComputeHashCode(NamespaceUri uri, string local)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        return 0x5004a00b ^ Str.StringTool.JavaHashCode(local) ^ uri.GetHashCode();
    }

    /// <summary>Whether two names are equal and have the same prefix.</summary>
    public bool IsIdentical(IIdentityComparable other) =>
        other is StructuredQName q && Equals(q) && q.Prefix == Prefix;

    /// <summary>A hash code that also depends on the prefix.</summary>
    public int IdentityHashCode() => GetHashCode() ^ Str.StringTool.JavaHashCode(Prefix);

    /// <summary>Equality as <see cref="Equals(StructuredQName)"/>.</summary>
    public static bool operator ==(StructuredQName? left, StructuredQName? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>Inequality as <see cref="Equals(StructuredQName)"/>.</summary>
    public static bool operator !=(StructuredQName? left, StructuredQName? right) => !(left == right);
}
