// Ported from net/sf/saxon/type/BuiltInListType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// The built-in list types: <c>xs:NMTOKENS</c>, <c>xs:IDREFS</c>, <c>xs:ENTITIES</c>, and the
/// type of <c>xsi:schemaLocation</c> (a list of <c>xs:anyURI</c>).
/// </summary>
/// <remarks>Not ported: <c>analyzeContentExpression</c> (schema validation: Saxon-EE).</remarks>
internal sealed class BuiltInListType : IListType
{
    private readonly BuiltInAtomicType _itemType;

    /// <summary><c>xs:ENTITIES</c>.</summary>
    public static readonly BuiltInListType Entities = MakeListType(NamespaceUri.Schema, "ENTITIES");

    /// <summary><c>xs:IDREFS</c>.</summary>
    public static readonly BuiltInListType Idrefs = MakeListType(NamespaceUri.Schema, "IDREFS");

    /// <summary><c>xs:NMTOKENS</c>.</summary>
    public static readonly BuiltInListType Nmtokens = MakeListType(NamespaceUri.Schema, "NMTOKENS");

    /// <summary>The type of <c>xsi:schemaLocation</c>, a list of <c>xs:anyURI</c>.</summary>
    public static readonly BuiltInListType AnyUris = MakeListType(NamespaceUri.SchemaInstance, "anonymous_schemaLocationType");

    /// <summary>Creates a list type.</summary>
    /// <param name="fingerprint">The fingerprint of one of the built-in list types.</param>
    /// <exception cref="ArgumentException">Not a built-in list type.</exception>
    public BuiltInListType(int fingerprint)
    {
        Fingerprint = fingerprint;
        _itemType = fingerprint switch
        {
            StandardNames.XsEntities => BuiltInAtomicType.Entity,
            StandardNames.XsIdrefs => BuiltInAtomicType.IdRef,
            StandardNames.XsNmtokens => BuiltInAtomicType.Nmtoken,
            StandardNames.XsiSchemaLocationType => BuiltInAtomicType.AnyUri,
            _ => throw new ArgumentException("Not a built-in list type", nameof(fingerprint)),
        };
    }

    // Makes sure the types above have been made and registered with BuiltInType.
    internal static void EnsureRegistered()
    {
        _ = Entities;
    }

    private static BuiltInListType MakeListType(NamespaceUri ns, string localName)
    {
        var t = new BuiltInListType(StandardNames.GetFingerprint(ns, localName));
        BuiltInType.Register(t.Fingerprint, t);
        return t;
    }

    /// <inheritdoc/>
    public bool IsBuiltInType => true;

    /// <inheritdoc/>
    public string? SystemId => null;

    /// <inheritdoc/>
    public int RedefinitionLevel => 0;

    /// <summary>Collapse.</summary>
    public int WhitespaceAction => Whitespace.Collapse;

    /// <inheritdoc/>
    public SchemaValidationStatus ValidationStatus => SchemaValidationStatus.Validated;

    /// <summary>xs:anySimpleType.</summary>
    public ISchemaType BaseType => AnySimpleType.Instance;

    /// <inheritdoc/>
    public bool IsAtomicType => false;

    /// <inheritdoc/>
    public bool IsIdType => false;

    /// <summary>True for <c>xs:IDREFS</c>.</summary>
    public bool IsIdRefType => Fingerprint == StandardNames.XsIdrefs;

    /// <inheritdoc/>
    public bool IsListType => true;

    /// <inheritdoc/>
    public bool IsUnionType => false;

    /// <inheritdoc/>
    public bool IsAnonymousType => false;

    /// <summary>The type itself.</summary>
    public ISchemaType BuiltInBaseType => this;

    /// <inheritdoc/>
    public bool IsNamespaceSensitive => false;

    /// <inheritdoc/>
    public string Name => StandardNames.GetLocalName(Fingerprint);

    /// <summary>The XML Schema namespace (for the <c>xsi:schemaLocation</c> type too, as in the Java).</summary>
    public NamespaceUri TargetNamespace => NamespaceUri.Schema;

    /// <inheritdoc/>
    public string EQName => "Q{" + NamespaceConstant.Schema + "}" + Name;

    /// <inheritdoc/>
    public int Fingerprint { get; }

    /// <inheritdoc/>
    public string DisplayName => StandardNames.GetDisplayName(Fingerprint);

    /// <inheritdoc/>
    public bool IsComplexType => false;

    /// <inheritdoc/>
    public bool IsSimpleType => true;

    /// <inheritdoc/>
    public int Block => 0;

    /// <summary>Derivation by list.</summary>
    public int DerivationMethod => Derivation.DerivationList;

    /// <inheritdoc/>
    public bool AllowsDerivation(int derivation) => true;

    /// <inheritdoc/>
    public int FinalProhibitions => 0;

    /// <summary>The typed value of a node annotated with this type.</summary>
    /// <param name="node">The node.</param>
    /// <exception cref="XPathException">The node's value doesn't match the type.</exception>
    public IAtomicSequence Atomize(INodeInfo node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        try
        {
            return GetTypedValue(node.UnicodeStringValue, node.AllNamespaces, node.Configuration.ConversionRules);
        }
        catch (ValidationException err)
        {
            throw new XPathException("Internal error: value doesn't match its type annotation. " + err.Message);
        }
    }

    /// <inheritdoc/>
    public bool IsSameType(ISchemaType other) =>
        (other ?? throw new ArgumentNullException(nameof(other))).Fingerprint == Fingerprint;

    /// <inheritdoc/>
    public string Description => DisplayName;

    /// <summary>Does nothing.</summary>
    /// <param name="baseType">The base type.</param>
    /// <param name="block">The blocked derivations.</param>
    public void CheckTypeDerivationIsOk(ISchemaType baseType, int block)
    {
    }

    /// <summary>The local name, such as <c>NMTOKENS</c>.</summary>
    public string LocalName => StandardNames.GetLocalName(Fingerprint);

    /// <inheritdoc/>
    public StructuredQName StructuredQName => new("xs", NamespaceUri.Schema, LocalName);

    /// <summary>The type of the items, such as <c>xs:NMTOKEN</c>.</summary>
    public ISimpleType ItemType => _itemType;

    /// <summary>
    /// Checks a string is a valid list: at least one whitespace-separated token, each valid for the
    /// item type.
    /// </summary>
    /// <param name="value">The string.</param>
    /// <param name="nsResolver">Resolves namespace prefixes; or null.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <returns>Null if it is, otherwise the failure.</returns>
    public ValidationFailure? ValidateContent(UnicodeString value, INamespaceResolver? nsResolver, ConversionRules rules)
    {
        var found = false;
        foreach (var val in Whitespace.Tokens(value))
        {
            found = true;
            var v = _itemType.ValidateContent(val.UnicodeStringValue, nsResolver, rules);
            if (v is not null)
            {
                return v;
            }
        }
        if (!found)
        {
            return new ValidationFailure("The built-in list type " + StandardNames.GetDisplayName(Fingerprint) +
                                         " does not allow a zero-length list");
        }
        return null;
    }

    /// <summary>The typed value of a string: one value of the item type for each token.</summary>
    /// <param name="value">The string.</param>
    /// <param name="resolver">Resolves namespace prefixes; or null.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <exception cref="ValidationException">A token isn't valid for the item type.</exception>
    public IAtomicSequence GetTypedValue(UnicodeString value, INamespaceResolver? resolver, ConversionRules rules)
    {
        var result = new List<AtomicValue>();
        foreach (var item in Whitespace.Tokens(value))
        {
            foreach (var av in _itemType.GetTypedValue(item.UnicodeStringValue, resolver, rules))
            {
                result.Add(av);
            }
        }
        return new AtomicArray(result);
    }

    /// <inheritdoc/>
    public UnicodeString Preprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public UnicodeString Postprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public bool IsZeroLength => false;
}
