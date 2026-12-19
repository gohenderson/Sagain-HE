// Ported from net/sf/saxon/functions/ParseXml.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:parse-xml()</c>: parses a string as an XML document.</summary>
/// <remarks>
/// The document is parsed as <see cref="Configuration.BuildDocumentTree(TextReader, string)"/>
/// parses: its DTD, external DTD and external entities are read, through the resource resolvers
/// (only <c>file:</c> URIs by default: SECURITY.md), as Saxon's Java parser reads them. As in SaxonCS, the string is parsed with a pull parser (the Java's
/// <c>parseXmlPull</c>), so every parsing error is FODC0006. Whitespace isn't stripped: the
/// Java strips whitespace in element-only content, which only a DTD that declares it can show
/// (<c>IgnorableSpaceStrippingRule</c>), and that isn't ported. XPath 4.0's options map and
/// binary input aren't ported (XPath 3.1 has neither).
/// </remarks>
internal class ParseXml : SystemFunction
{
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
        return ParseXmlPull(input, StaticBaseUriString, context);
    }

    private static INodeInfo ParseXmlPull(AtomicValue inputArg, string? baseUri, IXPathContext context)
    {
        try
        {
            if (context.Controller is null)
            {
                throw new XPathException("parse-xml() function is not available in this environment");
            }
            var config = context.Configuration;
            if (inputArg is not StringValue)
            {
                throw new XPathException("Input to parse-xml() must be either a string or a binary value", "XPTY0004");
            }
            var inputXml = inputArg.StringValue;
            if (inputXml.Length != 0 && inputXml[0] == '﻿')
            {
                inputXml = inputXml.Substring(1); // strip a leading byte order mark
            }
            var root = config.BuildDocumentTree(new StringReader(inputXml), baseUri).RootNode;
            if (root is TinyDocumentImpl node)
            {
                node.SetBaseUri(baseUri);
                node.TreeInfo.SetUserData("saxon:document-uri", "");
            }
            return root;
        }
        catch (XPathException err)
        {
            var xe = new XPathException(MakeParsingErrorMessage(err), "FODC0006");
            xe.MaybeSetContext(context);
            throw xe;
        }
    }

    private static string MakeParsingErrorMessage(XPathException err)
    {
        var msg = "First argument to parse-xml() is not a well-formed and valid XML document. ";
        msg += err.Message;
        if (err.InnerException is not null)
        {
            msg += err.InnerException.Message;
        }
        return msg;
    }
}
