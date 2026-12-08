// New in the port: the serialization parameters that Java's javax.xml.transform.OutputKeys names.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>The names of the standard serialization parameters, as JAXP's <c>OutputKeys</c> has them.</summary>
public static class OutputKeys
{
    /// <summary>The output method: xml, html, xhtml, text, json, adaptive, or a QName.</summary>
    public const string Method = "method";

    /// <summary>The version of the output method.</summary>
    public const string Version = "version";

    /// <summary>The encoding.</summary>
    public const string Encoding = "encoding";

    /// <summary>Whether to leave out the XML declaration.</summary>
    public const string OmitXmlDeclaration = "omit-xml-declaration";

    /// <summary>The XML declaration's standalone value.</summary>
    public const string Standalone = "standalone";

    /// <summary>The public identifier of the document type declaration.</summary>
    public const string DoctypePublic = "doctype-public";

    /// <summary>The system identifier of the document type declaration.</summary>
    public const string DoctypeSystem = "doctype-system";

    /// <summary>The elements whose text is written as CDATA sections, as Clark names.</summary>
    public const string CdataSectionElements = "cdata-section-elements";

    /// <summary>Whether to indent.</summary>
    public const string Indent = "indent";

    /// <summary>The media type.</summary>
    public const string MediaType = "media-type";
}
