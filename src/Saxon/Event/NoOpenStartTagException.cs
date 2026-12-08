// Ported from net/sf/saxon/event/NoOpenStartTagException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Trans;
using Saxon.Type;

namespace Saxon.Event;

/// <summary>The error of writing an attribute or namespace node where there's no start tag open for it.</summary>
public class NoOpenStartTagException : XPathException
{
    /// <summary>Creates the error.</summary>
    /// <param name="message">The message.</param>
    public NoOpenStartTagException(string message)
        : base(message)
    {
    }

    /// <summary>Makes the error for a node, with the message and code of the host language.</summary>
    /// <param name="nodeKind">The node's kind: attribute or namespace.</param>
    /// <param name="name">The node's name.</param>
    /// <param name="hostLanguage">The host language.</param>
    /// <param name="parentIsDocument">Whether the node's parent would be a document node.</param>
    /// <param name="startElementLocationId">Where the last start tag was written, or null.</param>
    public static NoOpenStartTagException MakeNoOpenStartTagException(int nodeKind, string name, HostLanguage hostLanguage,
        bool parentIsDocument, ILocation? startElementLocationId)
    {
        string message;
        string errorCode;
        if (parentIsDocument)
        {
            var kind = nodeKind == SaxonType.Attribute ? "an attribute" : "a namespace";
            message = "Cannot output " + kind + " node (" + name + ") whose parent is a document node";
            errorCode = hostLanguage == Api.HostLanguage.Xslt ? "XTDE0420" : "XPTY0004";
        }
        else
        {
            var kind = nodeKind == SaxonType.Attribute ? "An attribute" : "A namespace";
            message = kind + " node (" + name + ") cannot be output after a child of the containing element";
            errorCode = hostLanguage == Api.HostLanguage.Xslt ? "XTDE0410" : "XQTY0024";
        }
        if (startElementLocationId is not null && startElementLocationId.LineNumber != -1)
        {
            message += ". Most recent element start tag was output at line " +
                       startElementLocationId.LineNumber + " of module " +
                       AbbreviateLocationUri(startElementLocationId.SystemId);
        }
        var err = new NoOpenStartTagException(message);
        err.SetErrorCode(errorCode);
        return err;
    }

    // StandardDiagnostics.abbreviateLocationURIDefault: the part of the URI after its last "/".
    private static string AbbreviateLocationUri(string? uri)
    {
        if (uri is null)
        {
            return "*unknown*";
        }
        var slash = uri.LastIndexOf('/');
        return slash >= 0 && slash < uri.Length - 1 ? uri.Substring(slash + 1) : uri;
    }
}
