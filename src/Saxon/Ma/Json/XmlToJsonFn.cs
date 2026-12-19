// Ported from net/sf/saxon/ma/json/XMLToJsonFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Json;

/// <summary>The function <c>fn:xml-to-json()</c>.</summary>
/// <remarks>
/// Not ported: the streamer name, which only streaming (Saxon-EE) needs. An input that is not a document or
/// element node is the error FOJS0006 (SAXON-BUGS.md 55).
/// </remarks>
internal class XmlToJsonFn : SystemFunction, IPushableFunction
{
    /// <summary>The options of xml-to-json.</summary>
    /// <param name="version">The XPath version, such as 31.</param>
    /// <returns>The options.</returns>
    public static OptionsParameter MakeOptionsParameter(int version)
    {
        var xmlToJsonOptions = new OptionsParameter(version);
        xmlToJsonOptions.AddAllowedOption("indent", SequenceType.SingleBoolean, BooleanValue.False);
        xmlToJsonOptions.AddAllowedOption("escape-solidus", SequenceType.SingleBoolean, BooleanValue.True);
        return xmlToJsonOptions;
    }

    private sealed class Options
    {
        public bool Indent { get; set; }

        public bool EscapeSolidus { get; set; } = true;

        public bool RetainNumberFormat { get; set; }
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0].Head() is not INodeInfo xml)
        {
            return EmptySequence.Instance;
        }
        var options = GetOptions(context, arguments);
        var uniBuffer = new UnicodeBuilder();
        ConvertToJson(xml, uniBuffer, options, context);
        return new StringValue(uniBuffer.ToUnicodeString());
    }

    /// <inheritdoc/>
    public void Process(IOutputter destination, IXPathContext context, ISequence[] arguments)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0].Head() is INodeInfo xml)
        {
            var options = GetOptions(context, arguments);
            ConvertToJson(xml, destination.GetStringReceiver(false, Loc.None), options, context);
        }
    }

    private Options GetOptions(IXPathContext context, ISequence[] arguments)
    {
        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        var o = new Options { RetainNumberFormat = version >= 40 };
        if (Arity > 1)
        {
            var suppliedOptions = (MapItem?)arguments[1].Head() ?? EmptyMap.Instance40;
            var options = Details.OptionDetails!.ProcessSuppliedOptions(suppliedOptions, context, version);
            o.Indent = ((BooleanValue)options["indent"].Head()!).BoolValue;
            o.EscapeSolidus = ((BooleanValue)options["escape-solidus"].Head()!).BoolValue;
        }
        return o;
    }

    private static void ConvertToJson(INodeInfo xml, IUniStringConsumer output, Options options, IXPathContext context)
    {
        var pipe = context.Configuration.MakePipelineConfiguration();
        var receiver = new JsonReceiver(pipe, context, output)
        {
            Indenting = options.Indent,
            EscapeSolidus = options.EscapeSolidus,
        };
        receiver.SetRetainNumberFormat(options.RetainNumberFormat);
        if (xml.NodeKind is not (SaxonType.Document or SaxonType.Element))
        {
            // SAXON-BUGS.md 55: the Java copies any node, so an attribute throws
            // IllegalArgumentException and a text node, comment or processing instruction gives ""
            throw new XPathException("xml-to-json: the input must be a document or element node", "FOJS0006");
        }
        IReceiver r = receiver;
        if (xml.NodeKind == SaxonType.Document)
        {
            r = new DocumentValidator(r, "FOJS0006");
        }
        r.Open();
        xml.Copy(r, 0, Loc.None);
        r.Close();
    }
}
