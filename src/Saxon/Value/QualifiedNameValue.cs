// Ported from net/sf/saxon/value/QualifiedNameValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:QName or xs:NOTATION value: a prefix, a namespace URI and a local name.</summary>
/// <remarks>Left out: <c>toJaxpQName()</c>, which gives a <c>javax.xml.namespace.QName</c>.</remarks>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
internal abstract class QualifiedNameValue : AtomicValue, IAtomicMatchKey, IXPathComparable
{
    /// <summary>A value with the given name and type.</summary>
    protected QualifiedNameValue(StructuredQName qName, IAtomicMetadata metadata)
        : base(metadata)
    {
        StructuredQName = qName ?? throw new ArgumentNullException(nameof(qName));
    }

    /// <summary>
    /// A QName or NOTATION value of the given type, checking that the local name is an NCName
    /// and, for a type derived from xs:QName or xs:NOTATION, the type's facets.
    /// </summary>
    /// <exception cref="XPathException">The name or the value isn't valid.</exception>
    public static AtomicValue MakeQName(string? prefix, NamespaceUri uri, string local, IAtomicType targetType, UnicodeString lexicalForm, ConversionRules rules)
    {
        if (targetType is null)
        {
            throw new ArgumentNullException(nameof(targetType));
        }
        if (targetType.Fingerprint == StandardNames.XsQName)
        {
            return new QNameValue(prefix, uri, local, BuiltInAtomicType.QName, true);
        }
        QualifiedNameValue qnv = targetType.PrimitiveType == StandardNames.XsQName
            ? new QNameValue(prefix, uri, local, targetType, true)
            : new NotationValue(prefix, uri, local, targetType);
        var vf = targetType.Validate(qnv, lexicalForm, rules);
        if (vf is not null)
        {
            throw vf.MakeException();
        }
        return qnv;
    }

    /// <summary>The value itself.</summary>
    public override IAtomicMatchKey? AsMapKey(int specVersion) => this;

    /// <summary>The lexical form: <c>prefix:local</c>, or just the local name if there is no prefix.</summary>
    public sealed override UnicodeString PrimitiveStringValue => StringView.Of(StructuredQName.DisplayName).Tidy();

    /// <summary>The name in Clark notation, <c>{uri}local</c>.</summary>
    public string ClarkName => StructuredQName.ClarkName;

    /// <summary>The name as an EQName, <c>Q{uri}local</c>.</summary>
    public string EQName => StructuredQName.EQName;

    /// <summary>The local part of the name.</summary>
    public string LocalName => StructuredQName.LocalPart;

    /// <summary>The namespace URI (<see cref="NamespaceUri.Null"/> if none).</summary>
    public NamespaceUri NamespaceUri => StructuredQName.NamespaceUri;

    /// <summary>The prefix, or the empty string if none.</summary>
    public string Prefix => StructuredQName.Prefix;

    /// <summary>The name.</summary>
    public StructuredQName StructuredQName { get; }

    /// <inheritdoc/>
    public override IAtomicMatchKey? GetXPathMatchKey(IStringCollator collator, int implicitTimezone, int specVersion) => this;

    /// <summary>The value itself under XPath 4.0, where QNames are ordered; otherwise null.</summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? this : null;

    /// <summary>Compares by namespace URI, then local name, by code points (XPath 4.0).</summary>
    /// <exception cref="InvalidCastException">The other value isn't of the same primitive type.</exception>
    public int CompareTo(IXPathComparable? other)
    {
        if (other is QualifiedNameValue q2 && ReferenceEquals(PrimitiveType, q2.PrimitiveType))
        {
            var collator = CodepointCollator.Instance;
            var nsDiff = collator.CompareStrings(StringView.Of(NamespaceUri.ToString()), StringView.Of(q2.NamespaceUri.ToString()));
            var result = nsDiff == 0
                ? collator.CompareStrings(StringView.Of(LocalName), StringView.Of(q2.LocalName))
                : nsDiff;
            return Math.Sign(result);
        }
        throw new InvalidCastException();
    }

    /// <summary>Equal: the same type of value with the same namespace URI and local name.</summary>
    public abstract override bool Equals(object? obj);

    /// <inheritdoc/>
    public override int GetHashCode() => StructuredQName.GetHashCode();

    /// <summary>Identical: equal, and with the same prefix.</summary>
    public override bool IsIdentical(AtomicValue v) =>
        base.IsIdentical(v) && Prefix == ((QualifiedNameValue)v).Prefix;

    /// <inheritdoc/>
    public override int IdentityHashCode() => StructuredQName.IdentityHashCode();

    /// <summary>A form for messages, such as <c>QName("uri", "local")</c>.</summary>
    public override string Show() => "QName(\"" + NamespaceUri + "\", \"" + LocalName + "\")";
}
