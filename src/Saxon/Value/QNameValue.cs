// Ported from net/sf/saxon/value/QNameValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:QName value.</summary>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
internal class QNameValue : QualifiedNameValue
{
    /// <summary>A QName value of the given type.</summary>
    public QNameValue(StructuredQName qName, IAtomicMetadata metadata)
        : base(qName, metadata)
    {
    }

    /// <summary>An xs:QName from its parts, without checking them.</summary>
    public QNameValue(string? prefix, NamespaceUri uri, string localName)
        : this(prefix, uri, localName, BuiltInAtomicType.QName)
    {
    }

    /// <summary>A QName of the given type from its parts, without checking them.</summary>
    public QNameValue(string? prefix, NamespaceUri uri, string localName, IAtomicType type)
        : base(new StructuredQName(prefix, uri, localName), type)
    {
    }

    /// <summary>A QName of the given type from its parts, checking them if asked.</summary>
    /// <exception cref="XPathException">
    /// The local name isn't an NCName (FORG0001), or there is a prefix but no namespace URI (FOCA0002).
    /// </exception>
    public QNameValue(string? prefix, NamespaceUri uri, string localName, IAtomicType type, bool check)
        : this(BuildStructuredQName(prefix, uri, localName, check), type)
    {
    }

    private static StructuredQName BuildStructuredQName(string? prefix, NamespaceUri uri, string localName, bool check)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (check && !NameChecker.IsValidNCName(localName))
        {
            throw new XPathException("Malformed local name in QName: '" + localName + '\'', "FORG0001");
        }
        prefix ??= "";
        if (check && uri.IsEmpty && prefix.Length != 0)
        {
            throw new XPathException("QName has null namespace but non-empty prefix", "FOCA0002");
        }
        return new StructuredQName(prefix, uri, localName);
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new QNameValue(StructuredQName, metadata);

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.QName;

    /// <summary>
    /// The local name (an xs:NCName), the namespace URI (an xs:anyURI) or the prefix (an
    /// xs:NCName, or null if there is none).
    /// </summary>
    /// <exception cref="NotSupportedException">Any other component.</exception>
    public override AtomicValue? GetComponent(AccessorComponent component)
    {
        switch (component)
        {
            case AccessorComponent.LocalName:
                return new StringValue(LocalName, BuiltInAtomicType.NCName);
            case AccessorComponent.Namespace:
                return new AnyUriValue(NamespaceUri.ToString());
            case AccessorComponent.Prefix:
                var prefix = Prefix;
                return prefix.Length == 0 ? null : new StringValue(prefix, BuiltInAtomicType.NCName);
            default:
                throw new NotSupportedException("Component of QName must be URI, Local Name, or Prefix");
        }
    }

    /// <summary>Equal: another xs:QName with the same namespace URI and local name.</summary>
    public override bool Equals(object? obj) => obj is QNameValue q && StructuredQName.Equals(q.StructuredQName);

    /// <inheritdoc/>
    public override int GetHashCode() => StructuredQName.GetHashCode();
}
