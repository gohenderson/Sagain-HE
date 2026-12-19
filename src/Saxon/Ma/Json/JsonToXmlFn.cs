// Ported from net/sf/saxon/ma/json/JsonToXMLFn.java (Saxon-HE 13.1).
// Copyright (c) 2011-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.QName;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Ma.Json;

/// <summary>The function <c>fn:json-to-xml()</c>.</summary>
internal class JsonToXmlFn : SystemFunction
{
    /// <summary>The options of json-to-xml.</summary>
    /// <param name="version">The XPath version, such as 31.</param>
    /// <returns>The options.</returns>
    public static OptionsParameter MakeOptionsParameter(int version)
    {
        var fallbackType = new SpecificFunctionType([SequenceType.SingleString], SequenceType.SingleAtomic);
        var parserType = new SpecificFunctionType([BuiltInAtomicType.UntypedAtomic.One()], SequenceType.OptionalItem);
        var jsonToXmlOptions = new OptionsParameter(version);
        jsonToXmlOptions.AddAllowedOption("liberal", SequenceType.SingleBoolean, BooleanValue.False);
        jsonToXmlOptions.AddAllowedOption("duplicates", SequenceType.SingleString, null);
        jsonToXmlOptions.SetAllowedValues("duplicates", "FOJS0005", "reject", "use-first", "retain");
        jsonToXmlOptions.AddAllowedOption("validate", SequenceType.SingleBoolean, BooleanValue.False);
        jsonToXmlOptions.AddAllowedOption("escape", SequenceType.SingleBoolean, BooleanValue.False);
        jsonToXmlOptions.AddAllowedOption("fallback", SequenceType.MakeOne(fallbackType), null);
        jsonToXmlOptions.AddAllowedOption("number-parser", SequenceType.MakeOne(parserType), null);
        return jsonToXmlOptions;
    }

    /// <summary>The type of the result (the Java's <c>RESULT_TYPE</c>): a document node holding an element in the <c>fn:</c> namespace.</summary>
    public static IItemType JsonResultType { get; } = new DocumentNodeType(
        new PortableNamedXNodeType(SaxonType.Element, new NamespaceQNameTest(NamespaceUri.Fn)));

    /// <summary>
    /// Decodes JSON held as bytes into a string: the encoding is worked out from the bytes
    /// (UTF-8 if nothing says otherwise), and each character must be allowed in XML.
    /// </summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="binaryValue">The bytes.</param>
    /// <returns>The text.</returns>
    /// <exception cref="XPathException">A character isn't allowed in XML (FOUT1190).</exception>
    /// <exception cref="IOException">The bytes can't be read.</exception>
    public static StringValue DecodeBinary(IXPathContext context, byte[] binaryValue)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        Stream inputStream = new MemoryStream(binaryValue ?? throw new ArgumentNullException(nameof(binaryValue)));
        var encoding = Resource.EncodingDetector.InferStreamEncoding(inputStream, "UTF-8", null, out inputStream);
        var uBuilder = new UnicodeBuilder();
        var reader = Resource.ResourceLoader.GetReaderFromStream(inputStream, encoding, false);
        var checker = context.Configuration.ValidCharacterChecker;
        UnparsedTextFunction.ReadFile(checker, reader, false, uBuilder);
        return new StringValue(uBuilder.ToUnicodeString());
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var arg0 = arguments[0].Head();
        if (arg0 is null)
        {
            return EmptySequence.Instance;
        }
        var input = arg0.UnicodeStringValue;
        MapItem? options = null;
        if (Arity == 2)
        {
            options = (MapItem?)arguments[1].Head();
        }
        var result = Eval(input, options, context);
        return SequenceTool.ItemOrEmpty(result);
    }

    /// <summary>Parses JSON with the options supplied.</summary>
    /// <param name="input">The JSON.</param>
    /// <param name="options">The options map, or null.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The result: here, the XML representation's document node.</returns>
    /// <exception cref="XPathException">The JSON or the options are not valid.</exception>
    protected virtual IItem? Eval(UnicodeString input, MapItem? options, IXPathContext context)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var parser = new JsonParser();
        int flags;
        Dictionary<string, IGroundedValue>? checkedOptions = null;
        if (options is not null)
        {
            var version = RetainedStaticContext.PackageData.HostLanguageVersion;
            checkedOptions = Details.OptionDetails!.ProcessSuppliedOptions(options, context, version);
            // Saxon-HE's executables are never schema-aware
            flags = JsonParser.GetFlags(checkedOptions, true, false);
            if ((flags & JsonParser.DuplicatesLast) != 0)
            {
                throw new XPathException("json-to-xml: duplicates=use-last is not allowed", "FOJS0005");
            }
            if ((flags & JsonParser.DuplicatesSpecified) == 0)
            {
                flags |= (flags & JsonParser.Validate) != 0 ? JsonParser.DuplicatesRejected : JsonParser.DuplicatesRetained;
            }
        }
        else
        {
            flags = JsonParser.DuplicatesRetained;
        }
        flags |= JsonParser.NumericFormatRetained;
        var handler = new JsonHandlerXml(context, RetainedStaticContext, flags);
        if (checkedOptions is not null)
        {
            handler.SetFallbackFunction(checkedOptions, context);
            parser.SetNumberParser(checkedOptions);
        }
        parser.Parse(input.CodePoints(), flags, handler, context);
        return (IItem?)handler.GetResult();
    }
}
