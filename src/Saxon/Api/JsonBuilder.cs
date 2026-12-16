// Ported from net/sf/saxon/s9api/JsonBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon;
using Saxon.Functions;
using Saxon.Ma.Json;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Sagain.Api;

/// <summary>
/// Parses JSON text into XDM maps, arrays and atomic values, as <c>parse-json()</c> does. Made by
/// <see cref="Processor.NewJsonBuilder"/>.
/// </summary>
#pragma warning disable CA1708 // SaxonCS has both ParseJson and its obsolete synonym parseJson
public class JsonBuilder
#pragma warning restore CA1708
{
    private readonly Configuration _config;

    /// <summary>Creates a JSON builder.</summary>
    /// <param name="config">The configuration.</param>
    internal JsonBuilder(Configuration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>Whether to accept JSON that isn't strictly valid, as <c>parse-json()</c>'s
    /// <c>liberal</c> option does; false unless set.</summary>
    public bool Liberal { get; set; }

    /// <summary>Parses JSON text, with the options <c>liberal</c> (as <see cref="Liberal"/>) and
    /// <c>escape</c> true.</summary>
    /// <param name="jsonReader">The JSON text.</param>
    /// <returns>The value: a map, an array, an atomic value, or empty for JSON <c>null</c>.</returns>
    /// <exception cref="SaxonApiException">The text isn't JSON.</exception>
    public XdmValue ParseJson(TextReader jsonReader)
    {
        var options = new Dictionary<string, IGroundedValue>
        {
            ["liberal"] = BooleanValue.Get(Liberal),
            ["escape"] = BooleanValue.True,
        };
        return ParseJson(jsonReader, options);
    }

    /// <summary>Parses JSON text with the options of <c>parse-json()</c>.</summary>
    /// <param name="jsonReader">The JSON text.</param>
    /// <param name="options">The options, by name.</param>
    /// <returns>The value.</returns>
    /// <exception cref="SaxonApiException">The text isn't JSON, or an option is wrong.</exception>
    internal XdmValue ParseJson(TextReader jsonReader, IDictionary<string, IGroundedValue> options)
    {
        try
        {
            var context = new Controller(_config).NewXPathContext();
            var content = UnparsedTextFunction.Codepoints(_ => true, jsonReader);
            var result = ParseJsonFn.Parse(content, options, context);
            return XdmValue.Wrap(result is null ? EmptySequence.Instance : result);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Parses a string of JSON.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The value.</returns>
    /// <exception cref="SaxonApiException">The text isn't JSON.</exception>
    public XdmValue ParseJson(string json) => ParseJson(new StringReader(json));

    /// <summary>Parses JSON: <see cref="ParseJson(TextReader)"/>, under SaxonCS's obsolete name.</summary>
    /// <param name="jsonReader">The JSON text.</param>
    /// <exception cref="SaxonApiException">The JSON isn't valid.</exception>
    [Obsolete("Use ParseJson")]
#pragma warning disable IDE1006 // Named as in SaxonCS
    public XdmValue parseJson(TextReader jsonReader) => ParseJson(jsonReader);

    /// <summary>Parses JSON: <see cref="ParseJson(string)"/>, under SaxonCS's obsolete name.</summary>
    /// <param name="json">The JSON text.</param>
    /// <exception cref="SaxonApiException">The JSON isn't valid.</exception>
    [Obsolete("Use ParseJson")]
    public XdmValue parseJson(string json) => ParseJson(json);
#pragma warning restore IDE1006

    /// <summary>Reads and parses the JSON at a URI, as <c>json-doc()</c> does.</summary>
    /// <param name="uri">The absolute URI.</param>
    /// <returns>The value.</returns>
    /// <exception cref="SaxonApiException">The resource can't be read (FOUT1170), or isn't JSON.</exception>
    public XdmValue LoadJson(Uri uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        TextReader reader;
        try
        {
            reader = new Saxon.Lib.StandardUnparsedTextResolver().Resolve(uri.OriginalString, "utf-8", _config, false)
                     ?? throw new XPathException("Unable to resolve json-doc() URI " + uri.OriginalString, "FOUT1170");
        }
        catch (XPathException err)
        {
            err.MaybeSetErrorCode("FOUT1170");
            throw new SaxonApiException(err);
        }
        return ParseJson(reader);
    }
}
