// Ported from net/sf/saxon/value/NotationValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:NOTATION value.</summary>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
internal sealed class NotationValue : QualifiedNameValue
{
    /// <summary>An xs:NOTATION from its parts, checking them if asked.</summary>
    /// <exception cref="XPathException">
    /// The local name isn't an NCName (FORG0001), or there is a prefix but no namespace URI (FOCA0002).
    /// </exception>
    public NotationValue(string? prefix, NamespaceUri uri, string localName, bool check)
        : base(new StructuredQName(prefix, uri, localName), BuiltInAtomicType.Notation)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (check && !NameChecker.IsValidNCName(localName))
        {
            throw new XPathException("Malformed local name in NOTATION: '" + localName + '\'', "FORG0001");
        }
        prefix ??= "";
        if (check && uri.IsEmpty && prefix.Length != 0)
        {
            throw new XPathException("NOTATION has null namespace but non-empty prefix", "FOCA0002");
        }
    }

    /// <summary>An xs:NOTATION from its parts, without checking them.</summary>
    public NotationValue(string? prefix, NamespaceUri uri, string localName)
        : base(new StructuredQName(prefix, uri, localName), BuiltInAtomicType.Notation)
    {
    }

    /// <summary>A NOTATION of the given type from its parts, without checking them.</summary>
    public NotationValue(string? prefix, NamespaceUri uri, string localName, IAtomicType typeLabel)
        : base(new StructuredQName(prefix, uri, localName), typeLabel)
    {
    }

    /// <summary>A NOTATION value of the given type.</summary>
    public NotationValue(StructuredQName qName, IAtomicMetadata typeLabel)
        : base(qName, typeLabel)
    {
    }

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) => new NotationValue(StructuredQName, metadata);

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Notation;

    /// <summary>Equal: another xs:NOTATION with the same namespace URI and local name.</summary>
    public override bool Equals(object? obj) => obj is NotationValue n && StructuredQName.Equals(n.StructuredQName);

    /// <inheritdoc/>
    public override int GetHashCode() => StructuredQName.GetHashCode();

    /// <summary>Null: NOTATION values aren't ordered.</summary>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) => null;

    /// <summary>A form for messages, such as <c>NOTATION({uri}local)</c>.</summary>
    public override string Show() => "NOTATION(" + ClarkName + ')';
}
