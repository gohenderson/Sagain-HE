// Ported from net/sf/saxon/functions/Serialize.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:serialize()</c>, with one or two arguments.</summary>
/// <remarks>
/// The Java's <c>requiredTypes</c> tables and its commented-out <c>checkOptions</c> are unused
/// there and aren't ported: the options are checked by <see cref="MakeOptionsParameter"/>.
/// </remarks>
internal class Serialize : SystemFunction
{
    /// <summary>The options of serialize#2 when the parameters are a map.</summary>
    /// <param name="version">The XPath version, such as 31.</param>
    /// <returns>The options.</returns>
    public static OptionsParameter MakeOptionsParameter(int version)
    {
        var listOfQNames = BuiltInAtomicType.QName.ZeroOrMore();
        var op = new OptionsParameter(version);
        op.AddAllowedOption("allow-duplicate-names", SequenceType.SingleBoolean);
        op.AddAllowedOption("byte-order-mark", SequenceType.SingleBoolean);
        op.AddAllowedOption("cdata-section-elements", listOfQNames, EmptySequence.Instance);
        op.AddAllowedOption("canonical", SequenceType.SingleBoolean);
        op.AddAllowedOption("doctype-public", SequenceType.SingleString);
        op.AddAllowedOption("doctype-system", SequenceType.SingleString);
        op.AddAllowedOption("encoding", SequenceType.SingleString);
        op.AddAllowedOption("escape-solidus", SequenceType.SingleBoolean);
        op.AddAllowedOption("escape-uri-attributes", SequenceType.SingleBoolean);
        op.AddAllowedOption("html-version", BuiltInAtomicType.Decimal.One());
        op.AddAllowedOption("include-content-type", SequenceType.SingleBoolean);
        op.AddAllowedOption("indent", SequenceType.SingleBoolean);
        op.AddAllowedOption("item-separator", SequenceType.SingleString);
        op.AddAllowedOption("json-lines", SequenceType.SingleBoolean);
        op.AddAllowedOption("json-node-output-method", SequenceType.SingleString);
        op.AddAllowedOption("media-type", SequenceType.SingleString);
        op.AddAllowedOption("method", SequenceType.SingleString);
        op.AddAllowedOption("normalization-form", SequenceType.SingleString);
        op.AddAllowedOption("omit-xml-declaration", SequenceType.SingleBoolean);
        op.AddAllowedOption("standalone", BuiltInAtomicType.Boolean.ZeroOrOne());
        op.AddAllowedOption("suppress-indentation", listOfQNames);
        op.AddAllowedOption("undeclare-prefixes", SequenceType.SingleBoolean);
        op.AddAllowedOption("use-character-maps", MapType.AnyMapType.One());
        op.AddAllowedOption("version", SequenceType.SingleString);

        op.AddAllowedOption(Sx("attribute-order"), SequenceType.AtomicSequence);
        op.AddAllowedOption(Sx("canonical"), SequenceType.SingleBoolean);
        op.AddAllowedOption(Sx("character-representation"), SequenceType.SingleString);
        op.AddAllowedOption(Sx("conditional-cdata"), SequenceType.SingleBoolean);
        op.AddAllowedOption(Sx("double-space"), listOfQNames);
        op.AddAllowedOption(Sx("indent-spaces"), SequenceType.SingleInteger);
        op.AddAllowedOption(Sx("internal-dtd-subset"), SequenceType.SingleString);
        op.AddAllowedOption(Sx("line-length"), SequenceType.SingleInteger);
        op.AddAllowedOption(Sx("newline"), SequenceType.SingleString);
        op.AddAllowedOption(Sx("property-order"), SequenceType.StringSequence);
        op.AddAllowedOption(Sx("recognize-binary"), SequenceType.SingleBoolean);
        op.AddAllowedOption(Sx("require-well-formed"), SequenceType.SingleBoolean);
        op.AddAllowedOption(Sx("single-quotes"), SequenceType.SingleBoolean);
        op.AddAllowedOption(Sx("spec-version"), SequenceType.SingleString);
        op.AddAllowedOption(Sx("supply-source-locator"), SequenceType.SingleBoolean);
        op.AddAllowedOption(Sx("suppress-indentation"), listOfQNames);
        return op;
    }

    private static string Sx(string s) => "Q{" + NamespaceConstant.Saxon + "}" + s;

    // Converts a boolean value to a yes-no-type string.
    private static string ToYesNoTypeString(ISequence seqVal) =>
        ((BooleanValue)seqVal.Head()!).BoolValue ? "yes" : "no";

    // Converts a value to a yes-no-omit-type string.
    private static string ToYesNoOmitTypeString(ISequence seqVal)
    {
        var stringVal = "";
        if (seqVal is EmptySequence)
        {
            stringVal = "omit";
        }
        else if (seqVal.Head() is BooleanValue)
        {
            stringVal = ToYesNoTypeString(seqVal);
        }
        // otherwise invalid
        return stringVal;
    }

    // Converts a sequence of QNames to a qnames-type string (a space-separated list of the QNames).
    private static string ToQNamesTypeString(ISequence seqVal, bool allowStar)
    {
        var iterator = seqVal.Iterate();
        var stringVal = new StringBuilder();
        IItem? item;
        while ((item = iterator.Next()) is not null)
        {
            if (item is QNameValue qNameValue)
            {
                stringVal.Append(" Q{")
                    .Append(qNameValue.NamespaceUri.ToString())
                    .Append('}')
                    .Append(qNameValue.LocalName);
            }
            else if (allowStar && item is StringValue && item.StringValue == "*")
            {
                stringVal.Append(" *");
            }
            else
            {
                throw new XPathException("Invalid serialization parameter value: expected sequence of QNames "
                    + (allowStar ? "(or *) " : ""), "SEPM0017");
            }
        }
        return stringVal.ToString();
    }

    // Converts a sequence of strings to a single space-separated string.
    private static string ToSpaceSeparatedString(ISequence seqVal)
    {
        var iterator = seqVal.Iterate();
        var stringVal = new StringBuilder();
        IItem? item;
        while ((item = iterator.Next()) is not null)
        {
            stringVal.Append(' ').Append(item.UnicodeStringValue.ToString());
        }
        return stringVal.ToString();
    }

    // Converts a QName or string value to a method-type (or json-node-output-method-type) string.
    private static string ToMethodTypeString(ISequence seqVal)
    {
        var head = seqVal.Head()!;
        return head is QNameValue qNameValue
            ? "{" + qNameValue.NamespaceUri + "}" + qNameValue.LocalName
            : head.StringValue;
    }

    // Checks the entries of a map defining a character map: the keys must be one-character
    // strings and the values single strings.
    private static MapItem CheckCharacterMapOptions(MapItem map)
    {
        foreach (var pair in map.KeyValuePairs())
        {
            var key = pair.Key;
            if (key is not StringValue stringKey)
            {
                throw new XPathException(
                    "Keys in a character map must all be strings. Found a value of type " + key.ItemType, "XPTY0004");
            }
            if (stringKey.StringLength != 1)
            {
                throw new XPathException("Keys in a character map must all be one-character strings. Found " + Err.Wrap(key.Show()), "SEPM0016");
            }
            if (!SequenceType.SingleString.Matches(pair.Value))
            {
                throw new XPathException("Values in a character map must all be single strings. Found " + Err.Wrap(key.Show()), "XPTY0004");
            }
        }
        return map;
    }

    /// <summary>Makes a character map from a map whose keys are single characters and whose values are strings.</summary>
    /// <param name="charMap">The map.</param>
    /// <returns>The character map, named <c>output:serialization-parameters</c>.</returns>
    /// <exception cref="XPathException">A key isn't a single character (SEPM0016).</exception>
    public static CharacterMap ToCharacterMap(MapItem charMap)
    {
        if (charMap is null)
        {
            throw new ArgumentNullException(nameof(charMap));
        }
        var map = new Dictionary<int, string>();
        foreach (var kvp in charMap.KeyValuePairs())
        {
            var ch = kvp.Key.UnicodeStringValue;
            var str = kvp.Value.Head()!.StringValue;
            if (ch.Length != 1)
            {
                throw new XPathException("In the serialization parameter for the character map, each character to be mapped " +
                    "must be a single Unicode character", "SEPM0016");
            }
            var code = ch.CodePointAt(0);
            if (map.ContainsKey(code))
            {
                // This should never happen, because the keys of a map are unique
                throw new XPathException("In the serialization parameters, the character map contains two entries for the character \\u" +
                    (65536 + code).ToString("x", CultureInfo.InvariantCulture).Substring(1), "SEPM0018");
            }
            map[code] = str;
        }
        var name = new StructuredQName("output", NamespaceUri.Output, "serialization-parameters");
        return new CharacterMap(name, map);
    }

    private static SerializationProperties SerializationParamsFromMap(Dictionary<string, IGroundedValue> map)
    {
        var props = new OutputProperties();
        var charMapIndex = new CharacterMapIndex();

        void Set(string option, string property, Func<ISequence, string> convert)
        {
            if (map.TryGetValue(option, out var seqVal) && seqVal is not null)
            {
                props.SetProperty(property, convert(seqVal));
            }
        }

        static string Head(ISequence s) => s.Head()!.StringValue;

        Set("allow-duplicate-names", "allow-duplicate-names", ToYesNoTypeString);
        Set("byte-order-mark", "byte-order-mark", ToYesNoTypeString);
        Set("cdata-section-elements", "cdata-section-elements", s => ToQNamesTypeString(s, false));
        Set("canonical", "canonical", ToYesNoTypeString);
        Set("doctype-public", "doctype-public", Head);
        Set("doctype-system", "doctype-system", Head);
        Set("encoding", "encoding", Head);
        Set("escape-solidus", "escape-solidus", ToYesNoTypeString);
        Set("escape-uri-attributes", "escape-uri-attributes", ToYesNoTypeString);
        Set("html-version", "html-version", Head);
        Set("include-content-type", "include-content-type", ToYesNoTypeString);
        Set("indent", "indent", ToYesNoTypeString);
        Set("item-separator", "item-separator", Head);
        Set("json-lines", "json-lines", ToYesNoTypeString);
        Set("json-node-output-method", "json-node-output-method", ToMethodTypeString);
        Set("media-type", "media-type", Head);
        Set("method", OutputKeys.Method, ToMethodTypeString);
        Set("normalization-form", "normalization-form", Head);
        Set("omit-xml-declaration", "omit-xml-declaration", ToYesNoTypeString);
        Set("standalone", "standalone", ToYesNoOmitTypeString);
        Set("suppress-indentation", "suppress-indentation", s => ToQNamesTypeString(s, false));
        Set("undeclare-prefixes", "undeclare-prefixes", ToYesNoTypeString);
        if (map.TryGetValue("use-character-maps", out var maps) && maps is not null)
        {
            var characterMap = ToCharacterMap(CheckCharacterMapOptions((MapItem)maps.Head()!));
            charMapIndex.PutCharacterMap(NamespaceUri.Null.QName("charMap"), characterMap);
            props.SetProperty(SaxonOutputKeys.UseCharacterMaps, "charMap");
        }
        Set("version", "version", Head);

        // Saxon extension serialization parameters
        Set(Sx("attribute-order"), SaxonOutputKeys.AttributeOrder, s => ToQNamesTypeString(s, true));
        Set(Sx("canonical"), SaxonOutputKeys.Canonical, ToYesNoTypeString);
        Set(Sx("character-representation"), SaxonOutputKeys.CharacterRepresentation, Head);
        Set(Sx("double-space"), SaxonOutputKeys.DoubleSpace, s => ToQNamesTypeString(s, false));
        Set(Sx("indent-spaces"), SaxonOutputKeys.IndentSpaces, Head);
        Set(Sx("internal-dtd-subset"), SaxonOutputKeys.InternalDtdSubset, Head);
        Set(Sx("line-length"), SaxonOutputKeys.LineLength, Head);
        Set(Sx("newline"), SaxonOutputKeys.Newline, Head);
        Set(Sx("property-order"), SaxonOutputKeys.PropertyOrder, ToSpaceSeparatedString);
        Set(Sx("recognize-binary"), SaxonOutputKeys.RecognizeBinary, ToYesNoTypeString);
        Set(Sx("conditional-cdata"), SaxonOutputKeys.ConditionalCdata, ToYesNoTypeString);
        Set(Sx("require-well-formed"), SaxonOutputKeys.RequireWellFormed, ToYesNoTypeString);
        Set(Sx("single-quotes"), SaxonOutputKeys.SingleQuotes, ToYesNoTypeString);
        Set(Sx("supply-source-locator"), SaxonOutputKeys.SupplySourceLocator, ToYesNoTypeString);
        return new SerializationProperties(props, charMapIndex);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return EvalSerialize(arguments[0].Iterate(), arguments.Length == 1 ? null : arguments[1].Head(), context);
    }

    private StringValue EvalSerialize(ISequenceIterator iter, IItem? param, IXPathContext context)
    {
        SerializationProperties parameters;

        // The default parameter values are implementation-defined when an output:serialization-parameters
        // element is used (or when the argument is omitted), but are fixed by the specification when
        // a map (including an empty map) is supplied for the argument.
        if (param is not null)
        {
            if (param is INodeInfo paramNode)
            {
                if (paramNode.NodeKind != Type.SaxonType.Element ||
                    !NamespaceUri.Output.Equals(paramNode.NamespaceUri) ||
                    paramNode.LocalPart != "serialization-parameters")
                {
                    throw new XPathException("Second argument to fn:serialize() must be an element named {"
                        + NamespaceConstant.Output + "}serialization-parameters", "XPTY0004");
                }
                var sph = new SerializationParamsHandler();
                sph.SetSerializationParams(paramNode);
                parameters = sph.GetSerializationProperties();
            }
            else if (param is MapItem paramMap)
            {
                // Parameters supplied as QNames in the Saxon namespace become EQName strings
                foreach (var kvp in paramMap.KeyValuePairs())
                {
                    if (kvp.Key is QNameValue qName && qName.StructuredQName.HasUri(NamespaceUri.Saxon))
                    {
                        paramMap = paramMap.Put(new StringValue(qName.StructuredQName.EQName), kvp.Value);
                    }
                }
                var version = RetainedStaticContext.PackageData.HostLanguageVersion;
                var checkedOptions = Details.OptionDetails!.ProcessSuppliedOptions(paramMap, context, version);
                parameters = SerializationParamsFromMap(checkedOptions);
            }
            else
            {
                throw new XPathException("Second argument to fn:serialize() must either be an element named {"
                    + NamespaceConstant.Output + "}serialization-parameters, or a map (if using XPath 3.1)", "XPTY0004");
            }
        }
        else
        {
            parameters = new SerializationProperties(new OutputProperties());
        }

        var props = parameters.Properties;
        if (props.GetProperty(OutputKeys.Method) is null)
        {
            props.SetProperty(OutputKeys.Method, "xml");
        }
        if (props.GetProperty(OutputKeys.OmitXmlDeclaration) is null)
        {
            props.SetProperty(OutputKeys.OmitXmlDeclaration, "yes");
        }
        var pack = RetainedStaticContext.PackageData;
        if (props.GetProperty(SaxonOutputKeys.SpecVersion) is null)
        {
            props.SetProperty(SaxonOutputKeys.SpecVersion, pack.HostLanguageVersion.ToString(CultureInfo.InvariantCulture));
        }

        try
        {
            var builder = new UnicodeBuilder();
            var config = context.Configuration;
            var pipe = config.MakePipelineConfiguration();
            pipe.SetHostLanguage(pack.HostLanguage, pack.HostLanguageVersion);
            var output = config.SerializerFactory.GetReceiver(builder, parameters, pipe);
            output.Open();
            IItem? item;
            while ((item = iter.Next()) is not null)
            {
                output.Append(item);
            }
            output.Close();
            return new StringValue(builder.ToUnicodeString());
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithErrorCode("SENR0001")))
        {
            throw;
        }
    }
}
