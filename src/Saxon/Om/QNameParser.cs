// Ported from net/sf/saxon/om/QNameParser.java (Saxon-HE 13.1).
// Copyright (c) 2013-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>
/// Parses a QName written as a lexical QName (<c>prefix:local</c>) or, if allowed, an EQName
/// (<c>Q{uri}local</c>), resolving the prefix with a namespace resolver. Options set the error
/// codes, the namespace resolver and so on.
/// </summary>
/// <remarks>
/// Immutable: each <c>With…</c> method returns a new parser (or this one, if nothing changes).
/// The Java's <c>XQueryParser.Unescaper</c> callback is a <see cref="Func{T, TResult}"/> here
/// (the XQuery parser's unescaper).
/// </remarks>
internal class QNameParser
{
    private INamespaceResolver _resolver;
    private bool _acceptEQName;
    private string _errorOnBadSyntax = "XPST0003";
    private string _errorOnUnresolvedPrefix = "XPST0081";
    private Func<string, string>? _unescaper;
    private int _specVersion = 31;

    /// <summary>A parser that resolves prefixes with a namespace resolver.</summary>
    public QNameParser(INamespaceResolver resolver)
    {
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    }

    /// <summary>A parser that resolves prefixes with another namespace resolver.</summary>
    public QNameParser WithNamespaceResolver(INamespaceResolver resolver)
    {
        var qp2 = Copy();
        qp2._resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        return qp2;
    }

    /// <summary>
    /// A parser that does or doesn't accept EQNames, <c>Q{uri}local</c>, for a version of the
    /// language (31 for 3.1, 40 for 4.0, which allows <c>Q{uri}prefix:local</c> too).
    /// </summary>
    public QNameParser WithAcceptEQName(bool acceptEQName, int specVersion)
    {
        var qp2 = Copy();
        qp2._acceptEQName = acceptEQName;
        qp2._specVersion = specVersion;
        return qp2;
    }

    /// <summary>A parser that reports bad syntax with another error code (XPST0003 by default).</summary>
    public QNameParser WithErrorOnBadSyntax(string code)
    {
        if (code == _errorOnBadSyntax)
        {
            return this;
        }
        var qp2 = Copy();
        qp2._errorOnBadSyntax = code ?? throw new ArgumentNullException(nameof(code));
        return qp2;
    }

    /// <summary>A parser that reports an undeclared prefix with another error code (XPST0081 by default).</summary>
    public QNameParser WithErrorOnUnresolvedPrefix(string code)
    {
        if (code == _errorOnUnresolvedPrefix)
        {
            return this;
        }
        var qp2 = Copy();
        qp2._errorOnUnresolvedPrefix = code ?? throw new ArgumentNullException(nameof(code));
        return qp2;
    }

    /// <summary>
    /// A parser that unescapes the URI part of an EQName with a callback when it holds an
    /// <c>&amp;</c> (as XQuery needs). The callback may throw <see cref="XPathException"/>.
    /// </summary>
    public QNameParser WithUnescaper(Func<string, string>? unescaper)
    {
        var qp2 = Copy();
        qp2._unescaper = unescaper;
        return qp2;
    }

    private QNameParser Copy() => new(_resolver)
    {
        _acceptEQName = _acceptEQName,
        _specVersion = _specVersion,
        _errorOnBadSyntax = _errorOnBadSyntax,
        _errorOnUnresolvedPrefix = _errorOnUnresolvedPrefix,
        _unescaper = _unescaper,
    };

    /// <summary>
    /// Parses a QName (whitespace around it is ignored). The local part is checked; the prefix
    /// isn't, since an invalid prefix won't resolve.
    /// </summary>
    /// <param name="lexicalName">The QName, <c>prefix:local</c>, <c>local</c> or (if allowed) an EQName.</param>
    /// <param name="defaultNS">The namespace of a name with no prefix.</param>
    /// <exception cref="XPathException">The name is malformed (the bad-syntax code), its prefix isn't
    /// declared (the unresolved-prefix code), its URI is the xmlns namespace (XQST0070), or it's an EQName
    /// with a prefix and an empty URI (XPST0154).</exception>
    public StructuredQName Parse(string lexicalName, NamespaceUri defaultNS)
    {
        lexicalName = Whitespace.Trim(lexicalName);
        if (_acceptEQName && lexicalName.Length >= 4 && lexicalName[0] == 'Q' && lexicalName[1] == '{')
        {
            var endBrace = lexicalName.IndexOf('}');
            if (endBrace < 0)
            {
                throw new XPathException("Invalid EQName: closing brace not found", _errorOnBadSyntax);
            }
            if (endBrace == lexicalName.Length - 1)
            {
                throw new XPathException("Invalid EQName: local part is missing", _errorOnBadSyntax);
            }
            var uri = Whitespace.CollapseWhitespace(lexicalName.Substring(2, endBrace - 2));
            if (uri.IndexOf('{') >= 0)
            {
                throw new XPathException("Invalid EQName: URI contains opening brace", _errorOnBadSyntax);
            }
            if (_unescaper is not null && uri.IndexOf('&') >= 0)
            {
                uri = _unescaper(uri);
            }
            if (uri == NamespaceConstant.Xmlns)
            {
                throw new XPathException("The string '" + NamespaceConstant.Xmlns + "' cannot be used as a namespace URI", "XQST0070");
            }
            var prefixPlusLocal = lexicalName.Substring(endBrace + 1);
            var colon = prefixPlusLocal.IndexOf(':');
            if (colon >= 0)
            {
                if (_specVersion < 40)
                {
                    throw new XPathException("URIQualifiedName including prefix requires 4.0 to be enabled");
                }
                var prefix = prefixPlusLocal.Substring(0, colon);
                var local = prefixPlusLocal.Substring(colon + 1);
                CheckNCName(prefix);
                CheckNCName(local);
                if (uri.Length == 0)
                {
                    throw new XPathException("URI in URIQualifiedName cannot be empty if prefix is supplied", "XPST0154");
                }
                return new StructuredQName(prefix, NamespaceUri.Of(uri), local);
            }
            CheckNCName(prefixPlusLocal);
            return new StructuredQName(string.Empty, NamespaceUri.Of(uri), prefixPlusLocal);
        }
        try
        {
            var parts = NameChecker.GetQNameParts(lexicalName);
            CheckNCName(parts[1]);
            if (parts[0].Length == 0)
            {
                return new StructuredQName(string.Empty, defaultNS, parts[1]);
            }
            var nsUri = _resolver.GetUriForPrefix(parts[0], false)
                ?? throw new XPathException("Namespace prefix '" + parts[0] + "' has not been declared", _errorOnUnresolvedPrefix);
            return new StructuredQName(parts[0], nsUri, parts[1]);
        }
        catch (QNameException e)
        {
            throw new XPathException(e.Message, _errorOnBadSyntax);
        }
    }

    private void CheckNCName(string local)
    {
        if (!NameChecker.IsValidNCName(local))
        {
            throw new XPathException("Invalid EQName: local part is not a valid NCName", _errorOnBadSyntax);
        }
    }
}
