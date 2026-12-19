// Ported from net/sf/saxon/functions/ParseXmlFragment.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The function <c>fn:parse-xml-fragment()</c>: parses a string as an XML external parsed entity
/// (an optional text declaration, then any number of elements, with text, comments and
/// processing instructions between them) into a document node.
/// </summary>
/// <remarks>
/// The Java parses a skeleton document whose one element refers to the fragment as an external
/// entity, with an entity resolver that supplies the string, and drops the skeleton's element
/// (<c>OuterElementStripper</c>); it tries the configuration's parser and then a parser of its
/// own. SaxonCS replaces this with .NET's fragment parsing, and so does the port: the text
/// declaration is checked and taken off, and the rest is read with
/// <see cref="ConformanceLevel.Fragment"/>, with no DTD allowed, as in an external entity.
/// Whitespace isn't stripped (the Java's <c>IgnorableSpaceStrippingRule</c> has no DTD to go
/// by here). XPath 4.0's options map and binary input aren't ported.
/// </remarks>
internal class ParseXmlFragment : SystemFunction
{
    // An external parsed entity's text declaration (XML 1.0, 4.3.1): <?xml version? encoding?>,
    // where the encoding is required.
    private static readonly System.Text.RegularExpressions.Regex TextDeclaration = new(
        "^<\\?xml(?:[ \\t\\r\\n]+version[ \\t\\r\\n]*=[ \\t\\r\\n]*(?:\"1\\.[0-9]+\"|'1\\.[0-9]+'))?" +
        "[ \\t\\r\\n]+encoding[ \\t\\r\\n]*=[ \\t\\r\\n]*(?:\"[A-Za-z][A-Za-z0-9._-]*\"|'[A-Za-z][A-Za-z0-9._-]*')" +
        "[ \\t\\r\\n]*\\?>",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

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
        if (arguments[0].Head() is not AtomicValue input)
        {
            return EmptySequence.Instance;
        }
        return EvalParseXmlFragment(input, StaticBaseUriString, context);
    }

    private static INodeInfo EvalParseXmlFragment(AtomicValue inputArg, string? baseUri, IXPathContext context)
    {
        try
        {
            var controller = context.Controller
                ?? throw new XPathException("parse-xml-fragment() function is not available in this environment");
            var xml = inputArg.StringValue;
            if (xml.Length != 0 && xml[0] == '﻿')
            {
                xml = xml.Substring(1); // strip a leading byte order mark
            }
            if (xml.StartsWith("<?xml", StringComparison.Ordinal)
                && (xml.Length == 5 || xml[5] is ' ' or '\t' or '\r' or '\n' or '?'))
            {
                var m = TextDeclaration.Match(xml);
                if (!m.Success)
                {
                    throw new XPathException("The text declaration at the start of the fragment isn't well-formed " +
                        "(it needs an encoding, and can't have standalone)");
                }
                xml = xml.Substring(m.Length);
            }
            var settings = XmlReaderSender.MakeReaderSettings();
            settings.ConformanceLevel = ConformanceLevel.Fragment;
            settings.DtdProcessing = DtdProcessing.Prohibit;
            var builder = controller.MakeBuilder();
            builder.Durability = Durability.Temporary;
            if (builder is TinyBuilder tiny)
            {
                tiny.Statistics = controller.Configuration.TreeStatistics.FnParseStatistics;
            }
            builder.SystemId = baseUri;
            using (var reader = XmlReader.Create(new StringReader(xml), settings, baseUri))
            {
                XmlReaderSender.Send(reader, builder, baseUri, true);
            }
            var node = builder.CurrentRoot!;
            if (node is TinyDocumentImpl doc)
            {
                doc.SetBaseUri(baseUri);
            }
            else if (node is Tree.Linked.DocumentImpl linkedDoc)
            {
                linkedDoc.SetBaseUri(baseUri);
            }
            builder.Reset();
            return node;
        }
        catch (XPathException err)
        {
            var xe = new XPathException("First argument to parse-xml-fragment() is not a well-formed and " +
                "namespace-well-formed XML fragment. XML parser reported: " + err.Message, "FODC0006");
            xe.MaybeSetContext(context);
            throw xe;
        }
    }
}
