// Ported from net/sf/saxon/ma/json/JsonHandlerXML.java (Saxon-HE 13.1).
// Copyright (c) 2014-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Type;

namespace Sagain.Ma.Json;

/// <summary>A handler for the JSON parser that builds the XML representation of JSON (json-to-xml).</summary>
/// <remarks>
/// The Java writes through a <c>ComplexContentOutputter</c> to the controller's builder; the
/// port gives the controller's builder the same events directly, holding each element
/// back until its attributes are known, with the namespace of its name (<c>fn:</c>'s, as the
/// default namespace) as the outputter would add it. Validation (type annotations from the
/// schema for the XML representation) needs a schema-aware processor, which Saxon-HE isn't:
/// <c>validate: true</c> is an error (FOJS0004) before a handler is made, so this handler leaves
/// out the Java's schema types.
/// </remarks>
internal class JsonHandlerXml : JsonHandler
{
    private const string Prefix = "";
    private static readonly NamespaceMap Namespaces = NamespaceMap.Of(Prefix, NamespaceUri.Fn);

    private readonly Builder _builder;
    private readonly Stack<UnicodeString> _keys = new();
    private readonly Stack<bool> _inMap = new();
    private readonly Stack<HashSet<UnicodeString>> _mapKeys = new();
    private readonly bool _checkForDuplicates;
    private readonly NamePool _namePool;
    private readonly FingerprintedQName _mapQN;
    private readonly FingerprintedQName _arrayQN;
    private readonly FingerprintedQName _stringQN;
    private readonly FingerprintedQName _numberQN;
    private readonly FingerprintedQName _booleanQN;
    private readonly FingerprintedQName _nullQN;
    private readonly FingerprintedQName _keyQN;
    private readonly FingerprintedQName _escapedQN;
    private readonly FingerprintedQName _escapedKeyQN;

    // The element started but not yet given to the builder, and its attributes so far.
    private FingerprintedQName? _pendingElement;
    private IAttributeMap _pendingAttributes = EmptyAttributeMap.Instance;

    /// <summary>Creates the handler.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="rsc">The static context, whose base URI is the tree's.</param>
    /// <param name="flags">The parser's options.</param>
    /// <exception cref="XPathException">Validation was asked for (FOJS0004).</exception>
    public JsonHandlerXml(IXPathContext context, RetainedStaticContext rsc, int flags)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (rsc is null)
        {
            throw new ArgumentNullException(nameof(rsc));
        }
        Context = context;
        var config = context.Configuration;
        CharChecker = config.ValidCharacterChecker;
        Escape = (flags & JsonParser.Escape) != 0;
        AllowAnyTopLevel = (flags & JsonParser.AllowAnyTopLevel) != 0;
        Validate = (flags & JsonParser.Validate) != 0;
        _checkForDuplicates = Validate || (flags & JsonParser.DuplicatesRetained) == 0;
        _namePool = config.NamePool;
        _mapQN = QNameNS("map");
        _arrayQN = QNameNS("array");
        _stringQN = QNameNS("string");
        _numberQN = QNameNS("number");
        _booleanQN = QNameNS("boolean");
        _nullQN = QNameNS("null");
        _keyQN = QName("key");
        _escapedQN = QName("escaped");
        _escapedKeyQN = QName("escaped-key");
        if (Validate)
        {
            throw new XPathException("Schema validation not supported in this configuration", "FOJS0004");
        }
        _builder = (context.Controller ?? throw new Trans.NoDynamicContextException("No controller available")).MakeBuilder();
        if (_builder is TinyBuilder tiny)
        {
            tiny.Statistics = config.TreeStatistics.TemporaryTreeStatistics;
        }
        _builder.SystemId = rsc.StaticBaseUriString;
        _builder.Durability = Durability.Temporary;
        _builder.Open();
        _builder.StartDocument(ReceiverOption.None);
    }

    /// <summary>Whether any value may be at the top level.</summary>
    public bool AllowAnyTopLevel { get; }

    /// <summary>Whether the result is to be validated.</summary>
    public bool Validate { get; }

    private FingerprintedQName QName(string s) => new("", NamespaceUri.Null, s, _namePool);

    private FingerprintedQName QNameNS(string s) => new(Prefix, NamespaceUri.Fn, s, _namePool);

    /// <inheritdoc/>
    public override bool SetKey(UnicodeString key)
    {
        _keys.Push(key);
        return _checkForDuplicates && !_mapKeys.Peek().Add(key);
    }

    /// <summary>The document made.</summary>
    /// <returns>The document node.</returns>
    public override ISequence? GetResult()
    {
        _builder.EndDocument();
        _builder.Close();
        return _builder.CurrentRoot;
    }

    private static bool ContainsEscape(UnicodeString literal) => literal.IndexOf('\\') >= 0;

    private bool IsInMap => _inMap.Count > 0 && _inMap.Peek();

    // Starts an element, with a key attribute if it is in a map.
    private void StartElement(FingerprintedQName qn)
    {
        _pendingElement = qn;
        _pendingAttributes = EmptyAttributeMap.Instance;
        if (IsInMap)
        {
            var k = _keys.Pop();
            if (Escape)
            {
                MarkAsEscaped(k, true);
            }
            Attribute(_keyQN, k.ToString());
        }
    }

    private void Attribute(FingerprintedQName name, string value) =>
        _pendingAttributes = _pendingAttributes.Put(
            new AttributeInfo(name, AnySimpleType.Instance, value, Loc.None, ReceiverOption.None));

    private void StartContent()
    {
        _builder.StartElement(_pendingElement!, Untyped.Instance, _pendingAttributes, Namespaces, Loc.None, ReceiverOption.None);
        _pendingElement = null;
        _pendingAttributes = EmptyAttributeMap.Instance;
    }

    private void Characters(UnicodeString s) => _builder.Characters(s, Loc.None, ReceiverOption.None);

    private void EndElement() => _builder.EndElement();

    /// <inheritdoc/>
    public override void StartArray()
    {
        StartElement(_arrayQN);
        _inMap.Push(false);
        StartContent();
    }

    /// <inheritdoc/>
    public override void EndArray()
    {
        _inMap.Pop();
        EndElement();
    }

    /// <inheritdoc/>
    public override void StartMap()
    {
        StartElement(_mapQN);
        if (_checkForDuplicates)
        {
            _mapKeys.Push([]);
        }
        _inMap.Push(true);
        StartContent();
    }

    /// <inheritdoc/>
    public override void EndMap()
    {
        _inMap.Pop();
        if (_checkForDuplicates)
        {
            _mapKeys.Pop();
        }
        EndElement();
    }

    /// <inheritdoc/>
    public override void WriteNumeric(string asString, IItem parsedValue)
    {
        if (parsedValue is null)
        {
            throw new ArgumentNullException(nameof(parsedValue));
        }
        StartElement(_numberQN);
        StartContent();
        Characters(parsedValue.UnicodeStringValue);
        EndElement();
    }

    /// <inheritdoc/>
    public override void WriteString(UnicodeString val)
    {
        if (val is null)
        {
            throw new ArgumentNullException(nameof(val));
        }
        StartElement(_stringQN);
        if (Escape)
        {
            MarkAsEscaped(val, false);
        }
        StartContent();
        Characters(val);
        EndElement();
    }

    /// <inheritdoc/>
    protected override void MarkAsEscaped(UnicodeString escaped, bool isKey)
    {
        if (escaped is null)
        {
            throw new ArgumentNullException(nameof(escaped));
        }
        if (ContainsEscape(escaped) && Escape)
        {
            Attribute(isKey ? _escapedKeyQN : _escapedQN, "true");
        }
    }

    /// <inheritdoc/>
    public override void WriteBoolean(bool value)
    {
        StartElement(_booleanQN);
        StartContent();
        Characters(value ? StringConstants.True : StringConstants.False);
        EndElement();
    }

    /// <inheritdoc/>
    public override void WriteNull()
    {
        StartElement(_nullQN);
        StartContent();
        EndElement();
    }
}
