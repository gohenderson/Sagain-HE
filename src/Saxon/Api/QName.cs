// Ported from net/sf/saxon/s9api/QName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using System.Xml.Linq;
using Sagain.Lib;
using Sagain.Om;

namespace Sagain.Api;

/// <summary>
/// A qualified name: a namespace URI, a local name and a prefix. The prefix is kept for
/// display only: two names are equal when their URIs and local names are.
/// </summary>
/// <remarks>
/// The Java's constructor from <c>javax.xml.namespace.QName</c> has no .NET counterpart, and
/// its deprecated <c>getNamespaceURI</c> is <see cref="Uri"/>.
/// </remarks>
public sealed class QName : IEquatable<QName>
{
    private readonly StructuredQName _sqName;

    /// <summary>Makes a name from a prefix, a namespace URI and a local name.</summary>
    /// <param name="prefix">The prefix, or "" for none.</param>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public QName(string prefix, string uri, string localName)
    {
        _sqName = new StructuredQName(prefix, NamespaceUri.Of(uri), localName);
    }

    /// <summary>Makes a name from a namespace URI and a lexical name, which may have a prefix.</summary>
    /// <param name="uri">The namespace URI, or null or "" for none.</param>
    /// <param name="lexical">The name, as <c>local</c> or <c>prefix:local</c>.</param>
    public QName(string? uri, string lexical)
        : this(NamespaceUri.Of(uri ?? ""), lexical)
    {
    }

    /// <summary>Makes a name from a namespace URI and a lexical name, which may have a prefix.</summary>
    /// <param name="uri">The namespace URI.</param>
    /// <param name="lexical">The name, as <c>local</c> or <c>prefix:local</c>.</param>
    internal QName(NamespaceUri uri, string lexical)
    {
        if (lexical is null)
        {
            throw new ArgumentNullException(nameof(lexical));
        }
        var colon = lexical.IndexOf(':');
        _sqName = colon < 0
            ? new StructuredQName("", uri, lexical)
            : new StructuredQName(lexical.Substring(0, colon), uri, lexical.Substring(colon + 1));
    }

    /// <summary>Makes a name from a System.Xml qualified name (which has no prefix).</summary>
    /// <param name="qualifiedName">The name.</param>
    public QName(XmlQualifiedName qualifiedName)
        : this("", (qualifiedName ?? throw new ArgumentNullException(nameof(qualifiedName))).Namespace, qualifiedName.Name)
    {
    }

    /// <summary>Makes a name from a LINQ to XML name (which has no prefix).</summary>
    /// <param name="name">The name.</param>
    public QName(XName name)
        : this("", (name ?? throw new ArgumentNullException(nameof(name))).NamespaceName, name.LocalName)
    {
    }

    /// <summary>The name as a System.Xml qualified name, without its prefix.</summary>
    public XmlQualifiedName ToXmlQualifiedName() => new(LocalName, Uri);

    /// <summary>The name as a LINQ to XML name, without its prefix.</summary>
    public XName ToXName() => XName.Get(LocalName, Uri);

    /// <summary>The underlying name: <see cref="StructuredQName"/>.</summary>
    internal StructuredQName GetStructuredQName() => _sqName;

    /// <summary>Makes a name in no namespace.</summary>
    /// <param name="localName">The local name, which mustn't have a colon.</param>
    /// <exception cref="ArgumentException">The name has a colon.</exception>
    public QName(string localName)
    {
        if (localName is null)
        {
            throw new ArgumentNullException(nameof(localName));
        }
        if (localName.IndexOf(':') >= 0)
        {
            throw new ArgumentException("Local name contains a colon");
        }
        _sqName = new StructuredQName("", NamespaceUri.Null, localName);
    }

    /// <summary>
    /// Makes a name from a lexical QName (<c>prefix:local</c>, <c>local</c>, or an EQName),
    /// resolving its prefix against the namespaces in scope on an element. An unprefixed name
    /// takes the element's default namespace.
    /// </summary>
    /// <param name="lexicalQName">The name.</param>
    /// <param name="element">The element whose namespaces are used.</param>
    /// <exception cref="ArgumentException">The name isn't valid, or its prefix isn't declared.</exception>
    public QName(string lexicalQName, XdmNode element)
    {
        if (lexicalQName is null)
        {
            throw new ArgumentNullException(nameof(lexicalQName));
        }
        if (element is null)
        {
            throw new ArgumentNullException(nameof(element));
        }
        if (lexicalQName.StartsWith("{", StringComparison.Ordinal))
        {
            lexicalQName = "Q" + lexicalQName;
        }
        try
        {
            var node = element.UnderlyingNode;
            _sqName = StructuredQName.FromLexicalQName(lexicalQName, true, StructuredQName.Qupl,
                node.AllNamespaces ?? NamespaceMap.Empty);
        }
        catch (Sagain.Trans.XPathException err)
        {
            throw new ArgumentException(err.Message, err);
        }
    }

    /// <summary>Wraps a <see cref="StructuredQName"/>.</summary>
    /// <param name="sqName">The name.</param>
    internal QName(StructuredQName sqName)
    {
        _sqName = sqName ?? throw new ArgumentNullException(nameof(sqName));
    }

    /// <summary>Makes a name from Clark notation, <c>{uri}local</c> or <c>local</c>.</summary>
    /// <param name="expandedName">The name in Clark notation.</param>
    /// <exception cref="ArgumentException">The name is empty, has no closing brace, or has no local part.</exception>
    /// <remarks>
    /// The Java's test for a missing local part can never succeed (bug 86, SAXON-BUGS.md), so
    /// it makes a name with an empty local part from <c>{uri}</c>; the port reports the error.
    /// </remarks>
    public static QName FromClarkName(string expandedName)
    {
        if (string.IsNullOrEmpty(expandedName))
        {
            throw new ArgumentException("Supplied Clark name is null or empty");
        }
        string namespaceUri;
        string localName;
        if (expandedName[0] == '{')
        {
            var closeBrace = expandedName.IndexOf('}');
            if (closeBrace < 0)
            {
                throw new ArgumentException("No closing '}' in Clark name");
            }
            namespaceUri = expandedName.Substring(1, closeBrace - 1);
            if (closeBrace == expandedName.Length - 1)
            {
                throw new ArgumentException("Missing local part in Clark name");
            }
            localName = expandedName.Substring(closeBrace + 1);
        }
        else
        {
            namespaceUri = "";
            localName = expandedName;
        }
        return new QName("", namespaceUri, localName);
    }

    /// <summary>Makes a name from an EQName, <c>Q{uri}local</c> or <c>local</c>.</summary>
    /// <param name="expandedName">The EQName.</param>
    /// <exception cref="ArgumentException">The name has no closing brace or no local part.</exception>
    /// <remarks>
    /// As for <see cref="FromClarkName"/>, the port reports a missing local part, which the
    /// Java doesn't (bug 86). The Java reads the first two characters before it tests the length,
    /// so <c>Q</c> and the empty string fail with <c>StringIndexOutOfBoundsException</c> (bug
    /// 133); here <c>Q</c> is a name in no namespace and the empty string has no local part.
    /// </remarks>
    public static QName FromEQName(string expandedName)
    {
        if (expandedName is null)
        {
            throw new ArgumentNullException(nameof(expandedName));
        }
        if (expandedName.Length == 0)
        {
            throw new ArgumentException("Missing local part in EQName");
        }
        string namespaceUri;
        string localName;
        if (expandedName.Length >= 2 && expandedName[0] == 'Q' && expandedName[1] == '{')
        {
            var closeBrace = expandedName.IndexOf('}');
            if (closeBrace < 0)
            {
                throw new ArgumentException("No closing '}' in EQName");
            }
            namespaceUri = expandedName.Substring(2, closeBrace - 2);
            if (closeBrace == expandedName.Length - 1)
            {
                throw new ArgumentException("Missing local part in EQName");
            }
            localName = expandedName.Substring(closeBrace + 1);
        }
        else
        {
            namespaceUri = "";
            localName = expandedName;
        }
        return new QName("", namespaceUri, localName);
    }

    /// <summary>Whether the prefix (if any) and the local name are valid NCNames.</summary>
    /// <param name="processor">The processor (unused: names are checked by XML 1.0's rules).</param>
#pragma warning disable CA1801, IDE0060 // The Java's signature
    public bool IsValid(Processor processor) => IsValid();
#pragma warning restore CA1801, IDE0060

    /// <summary>Whether the prefix (if any) and the local name are valid NCNames.</summary>
    public bool IsValid()
    {
        var prefix = Prefix;
        if (prefix.Length != 0 && !NameChecker.IsValidNCName(prefix))
        {
            return false;
        }
        return NameChecker.IsValidNCName(LocalName);
    }

    /// <summary>The prefix, or "" for none.</summary>
    public string Prefix => _sqName.Prefix;

    /// <summary>The namespace URI, or "" for none.</summary>
    public string Uri => _sqName.NamespaceUri.ToString();

    /// <summary>The namespace URI.</summary>
    internal NamespaceUri NamespaceUri => _sqName.NamespaceUri;

    /// <summary>The local name.</summary>
    public string LocalName => _sqName.LocalPart;

    /// <summary>The name in Clark notation: <c>{uri}local</c>, or <c>local</c> for no namespace.</summary>
    public string ClarkName
    {
        get
        {
            var uri = NamespaceUri;
            return uri.IsEmpty ? LocalName : "{" + uri + "}" + LocalName;
        }
    }

    /// <summary>The name as an EQName: <c>Q{uri}local</c>, or <c>local</c> for no namespace.</summary>
    public string EQName
    {
        get
        {
            var uri = NamespaceUri;
            return uri.IsEmpty ? LocalName : "Q{" + uri + "}" + LocalName;
        }
    }

    /// <summary>The name as <c>prefix:local</c>, or <c>local</c> with no prefix.</summary>
    public override string ToString() => _sqName.DisplayName;

    /// <inheritdoc/>
    public override int GetHashCode() => _sqName.GetHashCode();

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as QName);

    /// <summary>Whether two names have the same namespace URI and local name.</summary>
    public bool Equals(QName? other) => other is not null && _sqName.Equals(other._sqName);

    /// <summary>The underlying name.</summary>
    internal StructuredQName StructuredQName => _sqName;

    private static QName Xs(string local) => new("xs", Sagain.Lib.NamespaceConstant.Schema, local);

#pragma warning disable CS1591 // The names of XML Schema's built-in types.
    public static readonly QName XsString = Xs("string");

#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS
    /// <summary><c>xs:anyURI</c>: <see cref="XsAnyUri"/>.</summary>
    public static readonly QName XS_ANYURI = Xs("anyURI");

    /// <summary><c>xs:boolean</c>: <see cref="XsBoolean"/>.</summary>
    public static readonly QName XS_BOOLEAN = Xs("boolean");

    /// <summary><c>xs:decimal</c>: <see cref="XsDecimal"/>.</summary>
    public static readonly QName XS_DECIMAL = Xs("decimal");

    /// <summary><c>xs:double</c>: <see cref="XsDouble"/>.</summary>
    public static readonly QName XS_DOUBLE = Xs("double");

    /// <summary><c>xs:float</c>: <see cref="XsFloat"/>.</summary>
    public static readonly QName XS_FLOAT = Xs("float");

    /// <summary><c>xs:integer</c>: <see cref="XsInteger"/>.</summary>
    public static readonly QName XS_INTEGER = Xs("integer");

    /// <summary><c>xs:QName</c>: <see cref="XsQName"/>.</summary>
    public static readonly QName XS_QNAME = Xs("QName");

    /// <summary><c>xs:string</c>: <see cref="XsString"/>.</summary>
    public static readonly QName XS_STRING = Xs("string");

    /// <summary><c>xs:untypedAtomic</c>: <see cref="XsUntypedAtomic"/>.</summary>
    public static readonly QName XS_UNTYPED_ATOMIC = Xs("untypedAtomic");
#pragma warning restore CA1707, IDE1006
    public static readonly QName XsBoolean = Xs("boolean");
    public static readonly QName XsDecimal = Xs("decimal");
    public static readonly QName XsFloat = Xs("float");
    public static readonly QName XsDouble = Xs("double");
    public static readonly QName XsDuration = Xs("duration");
    public static readonly QName XsDateTime = Xs("dateTime");
    public static readonly QName XsTime = Xs("time");
    public static readonly QName XsDate = Xs("date");
    public static readonly QName XsGYearMonth = Xs("gYearMonth");
    public static readonly QName XsGYear = Xs("gYear");
    public static readonly QName XsGMonthDay = Xs("gMonthDay");
    public static readonly QName XsGDay = Xs("gDay");
    public static readonly QName XsGMonth = Xs("gMonth");
    public static readonly QName XsHexBinary = Xs("hexBinary");
    public static readonly QName XsBase64Binary = Xs("base64Binary");
    public static readonly QName XsAnyUri = Xs("anyURI");
    public static readonly QName XsQName = Xs("QName");
    public static readonly QName XsNotation = Xs("NOTATION");
    public static readonly QName XsInteger = Xs("integer");
    public static readonly QName XsNonPositiveInteger = Xs("nonPositiveInteger");
    public static readonly QName XsNegativeInteger = Xs("negativeInteger");
    public static readonly QName XsLong = Xs("long");
    public static readonly QName XsInt = Xs("int");
    public static readonly QName XsShort = Xs("short");
    public static readonly QName XsByte = Xs("byte");
    public static readonly QName XsNonNegativeInteger = Xs("nonNegativeInteger");
    public static readonly QName XsPositiveInteger = Xs("positiveInteger");
    public static readonly QName XsUnsignedLong = Xs("unsignedLong");
    public static readonly QName XsUnsignedInt = Xs("unsignedInt");
    public static readonly QName XsUnsignedShort = Xs("unsignedShort");
    public static readonly QName XsUnsignedByte = Xs("unsignedByte");
    public static readonly QName XsNormalizedString = Xs("normalizedString");
    public static readonly QName XsToken = Xs("token");
    public static readonly QName XsLanguage = Xs("language");
    public static readonly QName XsNmtoken = Xs("NMTOKEN");
    public static readonly QName XsNmtokens = Xs("NMTOKENS");
    public static readonly QName XsName = Xs("Name");
    public static readonly QName XsNCName = Xs("NCName");
    public static readonly QName XsId = Xs("ID");
    public static readonly QName XsIdref = Xs("IDREF");
    public static readonly QName XsIdrefs = Xs("IDREFS");
    public static readonly QName XsEntity = Xs("ENTITY");
    public static readonly QName XsEntities = Xs("ENTITIES");
    public static readonly QName XsUntyped = Xs("untyped");
    public static readonly QName XsUntypedAtomic = Xs("untypedAtomic");
    public static readonly QName XsAnyAtomicType = Xs("anyAtomicType");
    public static readonly QName XsYearMonthDuration = Xs("yearMonthDuration");
    public static readonly QName XsDayTimeDuration = Xs("dayTimeDuration");
    public static readonly QName XsDateTimeStamp = Xs("dateTimeStamp");
#pragma warning restore CS1591
}
