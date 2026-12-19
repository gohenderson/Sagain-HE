// Ported from net/sf/saxon/style/XSLOutput.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:output</c> declaration.</summary>
/// <remarks>
/// The Java's <c>method</c> field is always null (the method attribute is handled with the
/// other serialization attributes), so its separate checks aren't kept.
/// </remarks>
internal sealed class XSLOutput : StyleElement
{
    /// <summary>
    /// The names of the serialization attributes of <c>xsl:output</c> and
    /// <c>xsl:result-document</c>. (Java <c>XSLResultDocument.fans</c>.)
    /// </summary>
    internal static readonly HashSet<string> FormattingAttributeNames = new(StringComparer.Ordinal)
    {
        "allow-duplicate-names", "build-tree", "byte-order-mark", "cdata-section-elements", "canonical",
        "doctype-public", "doctype-system", "encoding", "escape-solidus", "escape-uri-attributes",
        "html-version", "include-content-type", "indent", "item-separator", "json-lines",
        "json-node-output-method", "media-type", "method", "normalization-form", "omit-xml-declaration",
        "output-version", "parameter-document", "standalone", "suppress-indentation", "undeclare-prefixes",
        SaxonOutputKeys.AttributeOrder, SaxonOutputKeys.Canonical, SaxonOutputKeys.CharacterRepresentation,
        SaxonOutputKeys.ConditionalCdata, SaxonOutputKeys.DoubleSpace, SaxonOutputKeys.IndentSpaces,
        SaxonOutputKeys.InternalDtdSubset, SaxonOutputKeys.LineLength, SaxonOutputKeys.Newline,
        SaxonOutputKeys.NextInChain, SaxonOutputKeys.RecognizeBinary, SaxonOutputKeys.RequireWellFormed,
        SaxonOutputKeys.PropertyOrder, SaxonOutputKeys.SingleQuotes, SaxonOutputKeys.SupplySourceLocator,
    };

    private readonly Dictionary<string, string> _serializationAttributes = new(10);
    private Dictionary<string, string>? _userAttributes;
    private string? _useCharacterMaps;

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <summary>The output format's name, or null for the unnamed format.</summary>
    public StructuredQName? FormatQName { get; private set; }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? nameAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            var f = attName.StructuredQName.ClarkName;
            if (f == "name")
            {
                nameAtt = Whitespace.Trim(value);
            }
            else if (f == "version")
            {
                _serializationAttributes[f] = Whitespace.Trim(value);
            }
            else if (f == "use-character-maps")
            {
                _useCharacterMaps = value;
            }
            else if (f == "parameter-document")
            {
                var val = Whitespace.Trim(value);
                try
                {
                    val = ResolveUri.MakeAbsolute(val, BaseUri).ToAsciiString();
                }
                catch (FormatException e)
                {
                    CompileError(new XPathException(e.Message));
                }
                _serializationAttributes[f] = val;
            }
            else if (FormattingAttributeNames.Contains(f) && f != "output-version")
            {
                var val = value;
                if (f == SaxonOutputKeys.EscapeSolidus)
                {
                    RequireXslt40Attribute(f);
                }
                if (f == SaxonOutputKeys.Canonical)
                {
                    RequireXslt40Attribute(f);
                }
                if (f != SaxonOutputKeys.ItemSeparator && f != SaxonOutputKeys.Newline)
                {
                    val = Whitespace.Trim(val);
                }
                _serializationAttributes[f] = val;
            }
            else
            {
                var attributeUri = attName.NamespaceUri;
                if (attributeUri.Equals(NamespaceUri.Null) || attributeUri.Equals(NamespaceUri.Xslt) ||
                    attributeUri.Equals(NamespaceUri.Saxon))
                {
                    CheckUnknownAttribute(attName);
                }
                else
                {
                    var name = "{" + attributeUri + "}" + attName.LocalPart;
                    _userAttributes ??= new Dictionary<string, string>(5);
                    _userAttributes[name] = value;
                }
            }
        }
        if (nameAtt is not null)
        {
            FormatQName = MakeQName(nameAtt, "XTSE1570", "name");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckTopLevel("XTSE0010", false);
        CheckEmpty();
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        // Nothing to do: the properties are gathered by the principal stylesheet module.
    }

    /// <inheritdoc/>
    protected internal override void ProcessVersionAttribute(NamespaceUri ns) =>
        Version = ((StyleElement)Parent!).EffectiveVersion;

    /// <summary>
    /// Adds this declaration's output properties to <paramref name="details"/>, checking for
    /// conflicts with those of other declarations of the same precedence.
    /// </summary>
    /// <param name="details">The properties gathered so far.</param>
    /// <param name="precedences">The precedence of the declaration that gave each property.</param>
    /// <param name="thisPrecedence">This declaration's precedence.</param>
    internal void GatherOutputProperties(OutputProperties details, Dictionary<string, int> precedences, int thisPrecedence)
    {
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        if (precedences is null)
        {
            throw new ArgumentNullException(nameof(precedences));
        }
        var sf = Configuration.SerializerFactory;
        foreach (var entry in _serializationAttributes)
        {
            CheckAndPut(sf, entry.Key, entry.Value, details, precedences, thisPrecedence);
        }
        if (_serializationAttributes.ContainsKey(SaxonOutputKeys.NextInChain))
        {
            CheckAndPut(sf, SaxonOutputKeys.NextInChainBaseUri, SystemId ?? "", details, precedences, thisPrecedence);
        }
        if (_useCharacterMaps is not null)
        {
            var s = PrepareCharacterMaps(this, _useCharacterMaps, details);
            details.SetProperty(SaxonOutputKeys.UseCharacterMaps, s);
        }
        if (_userAttributes is not null)
        {
            foreach (var e in _userAttributes)
            {
                details.SetProperty(e.Key, e.Value);
            }
        }
    }

    private void CheckAndPut(SerializerFactory sf, string property, string value, OutputProperties props,
                             Dictionary<string, int> precedences, int thisPrecedence)
    {
        try
        {
            if (IsListOfNames(property))
            {
                var useDefaultNS = property != SaxonOutputKeys.AttributeOrder;
                var allowStar = property == SaxonOutputKeys.AttributeOrder;
                value = SaxonOutputKeys.ParseListOfNodeNames(value, this, useDefaultNS, false, allowStar, "XTSE0280");
            }
            if (IsQName(property) && value.IndexOf(':') >= 0)
            {
                value = ResolveQName.DoResolveQName(value, this).StructuredQName.EQName;
            }
            value = sf.CheckOutputProperty(property, value)!;
        }
        catch (XPathException err)
        {
            var code = property == "method" ? "XTSE1570" : "XTSE0020";
            if (property.IndexOf('{') >= 0)
            {
                CompileError(err.Message, code);
            }
            else
            {
                CompileErrorInAttribute(err.Message, code, property);
            }
            return;
        }
        var old = props.GetProperty(property);
        if (old is null)
        {
            props.SetProperty(property, value);
            precedences[property] = thisPrecedence;
        }
        else if (old == value)
        {
            // No conflict.
        }
        else if (IsListOfNames(property))
        {
            props.SetProperty(property, old + " " + value);
            precedences[property] = thisPrecedence;
        }
        else
        {
            if (!precedences.TryGetValue(property, out var oldPrec))
            {
                return;
            }
            if (oldPrec > thisPrecedence)
            {
                // The earlier value wins.
            }
            else if (oldPrec == thisPrecedence)
            {
                CompileError("Conflicting values for output property " + property, "XTSE1560");
            }
            else
            {
                throw new InvalidOperationException("Output properties must be processed in decreasing precedence order");
            }
        }
    }

    private static bool IsListOfNames(string property) =>
        property is "cdata-section-elements" or SaxonOutputKeys.SuppressIndentation
            or SaxonOutputKeys.AttributeOrder or SaxonOutputKeys.DoubleSpace;

    private static bool IsQName(string property) =>
        property is "method" or SaxonOutputKeys.JsonNodeOutputMethod;

    /// <summary>Processes a <c>use-character-maps</c> attribute.</summary>
    /// <param name="element">The element the attribute is on.</param>
    /// <param name="useCharacterMaps">The attribute's value.</param>
    /// <param name="details">The output properties so far.</param>
    /// <returns>The names of the character maps in Clark notation, each preceded by a space,
    /// followed by those already in the properties.</returns>
    public static string PrepareCharacterMaps(StyleElement element, string useCharacterMaps, OutputProperties details)
    {
        if (element is null)
        {
            throw new ArgumentNullException(nameof(element));
        }
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        var psm = element.PrincipalStylesheetModule;
        var existing = details.GetProperty(SaxonOutputKeys.UseCharacterMaps) ?? "";
        var s = new System.Text.StringBuilder();
        foreach (var displayname in Tokens(useCharacterMaps))
        {
            var qName = element.MakeQName(displayname, null, "use-character-maps");
            var decl = psm.GetCharacterMap(qName);
            if (decl is null)
            {
                element.CompileErrorInAttribute(
                    "No character-map named '" + displayname + "' has been defined", "XTSE1590", "use-character-maps");
            }
            s.Append(' ').Append(qName.ClarkName);
        }
        return s + existing;
    }
}
