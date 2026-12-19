// Ported from net/sf/saxon/ma/json/ParseJsonFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Json;

/// <summary>The function <c>fn:parse-json()</c>, which shares json-to-xml's parsing and options.</summary>
internal class ParseJsonFn : JsonToXmlFn
{
    /// <summary>The options of parse-json.</summary>
    /// <param name="version">The XPath version, such as 31.</param>
    /// <returns>The options.</returns>
    public static new OptionsParameter MakeOptionsParameter(int version)
    {
        var fallbackType = new SpecificFunctionType([SequenceType.SingleString], SequenceType.SingleAtomic);
        var parserType = new SpecificFunctionType([BuiltInAtomicType.UntypedAtomic.One()], SequenceType.OptionalItem);
        var parseJsonOptions = new OptionsParameter(version);
        parseJsonOptions.AddAllowedOption("liberal", SequenceType.SingleBoolean, BooleanValue.False);
        parseJsonOptions.AddAllowedOption("duplicates", SequenceType.SingleString, StringValue.Bmp("use-first"));
        parseJsonOptions.SetAllowedValues("duplicates", "FOJS0005", "reject", "use-first", "use-last");
        parseJsonOptions.AddAllowedOption("escape", SequenceType.SingleBoolean, BooleanValue.False);
        parseJsonOptions.AddAllowedOption("fallback", SequenceType.MakeOne(fallbackType), null);
        parseJsonOptions.AddAllowedOption("null", SequenceType.AnySequence, EmptySequence.Instance);
        parseJsonOptions.AddAllowedOption("number-parser", SequenceType.MakeOne(parserType), null);
        parseJsonOptions.AddAllowedOption("retain-order", SequenceType.SingleBoolean, BooleanValue.False);
        return parseJsonOptions;
    }

    /// <summary>Parses JSON with the options supplied.</summary>
    /// <param name="input">The JSON.</param>
    /// <param name="options">The options map, or null.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The result, usually a map or an array.</returns>
    /// <exception cref="XPathException">The JSON or the options are not valid.</exception>
    protected override IItem? Eval(UnicodeString input, MapItem? options, IXPathContext context)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        Dictionary<string, IGroundedValue>? checkedOptions = null;
        if (options is not null)
        {
            var version = RetainedStaticContext.PackageData.HostLanguageVersion;
            checkedOptions = Details.OptionDetails!.ProcessSuppliedOptions(options, context, version);
        }
        return Parse(input.CodePoints(), checkedOptions, context);
    }

    /// <summary>Parses JSON with checked options.</summary>
    /// <param name="input">The JSON, as code points.</param>
    /// <param name="options">The checked options, or null.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The result, or null when the JSON is <c>null</c> (by default).</returns>
    /// <exception cref="XPathException">The JSON or the options are not valid.</exception>
    public static IItem? Parse(IEnumerable<int> input, IDictionary<string, IGroundedValue>? options, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var parser = new JsonParser();
        IGroundedValue nullRepresentation = EmptySequence.Instance;
        var flags = 0;
        if (options is not null)
        {
            flags = JsonParser.GetFlags(options, false, false);
            if (options.TryGetValue("null", out var nullOption) && nullOption is not null)
            {
                nullRepresentation = nullOption;
            }
        }
        if ((flags & JsonParser.DuplicatesRetained) != 0)
        {
            throw new XPathException("parse-json: duplicates=retain is not allowed", "FOJS0005");
        }
        if ((flags & JsonParser.DuplicatesSpecified) == 0)
        {
            flags |= JsonParser.DuplicatesFirst;
        }
        var handler = new JsonHandlerMap(context, parser, flags);
        if (options is not null)
        {
            handler.SetFallbackFunction(options, context);
            handler.SetNullRepresentation(nullRepresentation);
            parser.SetNumberParser(options);
        }
        parser.Parse(input, flags, handler, context);
        return handler.GetResult()!.Head();
    }
}
