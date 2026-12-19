// Ported from net/sf/saxon/lib/NamespaceConstant.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Lib;

/// <summary>
/// Namespace URIs that Saxon knows, as constants, and a few helpers about them.
/// </summary>
internal static class NamespaceConstant
{
    /// <summary>A URI representing the null namespace (actually, an empty string)</summary>
    public const string Null = "";
    /// <summary>Fixed namespace name for XML: "http://www.w3.org/XML/1998/namespace".</summary>
    public const string Xml = "http://www.w3.org/XML/1998/namespace";
    /// <summary>Fixed namespace name for XSLT: "http://www.w3.org/1999/XSL/Transform"</summary>
    public const string Xslt = "http://www.w3.org/1999/XSL/Transform";
    /// <summary>Current namespace name for SAXON (from 7.0 onwards): "http://saxon.sf.net/"</summary>
    public const string Saxon = "http://saxon.sf.net/";
    /// <summary>Old namespace name for SAXON6: "http://icl.com/saxon"</summary>
    public const string Saxon6 = "http://icl.com/saxon";
    /// <summary>Fixed namespace name for the export of a Saxon stylesheet package</summary>
    public const string SaxonXsltExport = "http://ns.saxonica.com/xslt/export";
    /// <summary>Namespace name for XML Schema: "http://www.w3.org/2001/XMLSchema"</summary>
    public const string Schema = "http://www.w3.org/2001/XMLSchema";
    /// <summary>XML-schema-defined namespace for use in instance documents ("xsi")</summary>
    public const string SchemaInstance = "http://www.w3.org/2001/XMLSchema-instance";
    /// <summary>Namespace defined in XSD 1.1 for schema versioning</summary>
    public const string SchemaVersioning = "http://www.w3.org/2007/XMLSchema-versioning";
    /// <summary>Fixed namespace name for SAXON SQL extension: "http://saxon.sf.net/sql"</summary>
    public const string Sql = "http://saxon.sf.net/sql";
    /// <summary>Fixed namespace name for EXSLT/Common: "http://exslt.org/common"</summary>
    public const string ExsltCommon = "http://exslt.org/common";
    /// <summary>Fixed namespace name for EXSLT/math: "http://exslt.org/math"</summary>
    public const string ExsltMath = "http://exslt.org/math";
    /// <summary>Fixed namespace name for EXSLT/sets: "http://exslt.org/sets"</summary>
    public const string ExsltSets = "http://exslt.org/sets";
    /// <summary>Fixed namespace name for EXSLT/date: "http://exslt.org/dates-and-times"</summary>
    public const string ExsltDatesAndTimes = "http://exslt.org/dates-and-times";
    /// <summary>Fixed namespace name for EXSLT/random: "http://exslt.org/random"</summary>
    public const string ExsltRandom = "http://exslt.org/random";
    /// <summary>The standard namespace for functions and operators</summary>
    public const string Fn = "http://www.w3.org/2005/xpath-functions";
    /// <summary>The standard namespace for XQuery output declarations</summary>
    public const string Output = "http://www.w3.org/2010/xslt-xquery-serialization";
    /// <summary>The standard namespace for system error codes</summary>
    public const string Err = "http://www.w3.org/2005/xqt-errors";
    /// <summary>Predefined XQuery namespace for local functions</summary>
    public const string Local = "http://www.w3.org/2005/xquery-local-functions";
    /// <summary>Math namespace for the XPath 3.0 math functions</summary>
    public const string Math = "http://www.w3.org/2005/xpath-functions/math";
    /// <summary>Namespace URI for XPath 3.0 functions associated with maps</summary>
    public const string MapFunctions = "http://www.w3.org/2005/xpath-functions/map";
    /// <summary>Namespace URI for XPath 3.1 functions associated with arrays</summary>
    public const string ArrayFunctions = "http://www.w3.org/2005/xpath-functions/array";
    /// <summary>The XHTML namespace http://www.w3.org/1999/xhtml</summary>
    public const string Xhtml = "http://www.w3.org/1999/xhtml";
    /// <summary>The SVG namespace</summary>
    public const string Svg = "http://www.w3.org/2000/svg";
    /// <summary>The MathML namespace</summary>
    public const string Mathml = "http://www.w3.org/1998/Math/MathML";
    /// <summary>The XMLNS namespace (used in DOM)</summary>
    public const string Xmlns = "http://www.w3.org/2000/xmlns/";
    /// <summary>The XLink namespace</summary>
    public const string Xlink = "http://www.w3.org/1999/xlink";
    /// <summary>The xquery namespace for the XQuery 3.0 declare option</summary>
    public const string Xquery = "http://www.w3.org/2012/xquery";
    /// <summary>Namespace for types representing external Java objects</summary>
    public const string JavaType = "http://saxon.sf.net/java-type";
    /// <summary>Namespace for types representing external .NET objects</summary>
    public const string DotNetType = "http://saxon.sf.net/clitype";
    /// <summary>Namespace for names allocated to anonymous types. This exists so that a name fingerprint can be allocated for use as a type annotation.</summary>
    public const string Anonymous = "http://ns.saxonica.com/anonymous-type";
    /// <summary>Namespace for the Saxon serialization of the schema component model</summary>
    public const string Scm = "http://ns.saxonica.com/schema-component-model";
    /// <summary>URI identifying the Saxon object model for use in the JAXP 1.3 XPath API</summary>
    public const string ObjectModelSaxon = "http://saxon.sf.net/jaxp/xpath/om";
    /// <summary>URI identifying the XOM object model for use in the JAXP 1.3 XPath API</summary>
    public const string ObjectModelXom = "http://www.xom.nu/jaxp/xpath/xom";
    /// <summary>URI identifying the JDOM object model for use in the JAXP 1.3 XPath API</summary>
    public const string ObjectModelJdom = "http://jdom.org/jaxp/xpath/jdom";
    /// <summary>URI identifying the AXIOM object model for use in the JAXP 1.3 XPath API</summary>
    public const string ObjectModelAxiom = "http://ws.apache.org/jaxp/xpath/axiom";
    /// <summary>URI identifying the DOM4J object model for use in the JAXP 1.3 XPath API</summary>
    public const string ObjectModelDom4j = "http://www.dom4j.org/jaxp/xpath/dom4j";
    /// <summary>URI identifying the .NET DOM object model (not used, but needed for consistency)</summary>
    public const string ObjectModelDotNetDom = "http://saxon.sf.net/object-model/dotnet/dom";
    /// <summary>URI identifying the DOMINO object model (not used, but needed for consistency)</summary>
    public const string ObjectModelDomino = "http://saxon.sf.net/object-model/domino";
    /// <summary>URI identifying the Unicode codepoint collation</summary>
    public const string CodepointCollationUri = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    /// <summary>URI identifying the HTML5 ascii-case-blind collation</summary>
    public const string Html5CaseBlindCollationUri = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";
    /// <summary>URI identifying the Unicode case-blind collation</summary>
    public const string UnicodeCaseBlindCollationUri = "http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive";
    /// <summary>URI for the names of generated variables</summary>
    public const string SaxonGeneratedVariable = Saxon + "generated-variable";
    /// <summary>URI for the Saxon configuration file</summary>
    public const string SaxonConfiguration = "http://saxon.sf.net/ns/configuration";
    /// <summary>URI for the EXPath zip module</summary>
    public const string ExpathZip = "http://expath.org/ns/zip";
    /// <summary>URI for the user extension calls in SaxonJS</summary>
    public const string GlobalJs = "http://saxonica.com/ns/globalJS";
    /// <summary>URI for the user extension calls in SaxonC for C++ and PHP</summary>
    public const string Php = "http://php.net/xsl";
    /// <summary>URI for interactive XSLT extensions in Saxon-CE and SaxonJS</summary>
    public const string Ixsl = "http://saxonica.com/ns/interactiveXSLT";

    /// <summary>
    /// The conventional prefix for a namespace URI ("xsl" for XSLT, "xs" for XML Schema and so
    /// on), or null if it has none.
    /// </summary>
    public static string? GetConventionalPrefix(string uri) => uri switch
    {
        Xslt => "xsl",
        Fn => "fn",
        Xml => "xml",
        Schema => "xs",
        SchemaInstance => "xsi",
        Ixsl => "ixsl",
        GlobalJs => "js",
        Saxon => "saxon",
        SaxonGeneratedVariable => "vv",
        Math => "math",
        MapFunctions => "map",
        ArrayFunctions => "array",
        Err => "err",
        _ => null,
    };

    /// <summary>The namespace URI for a conventional prefix, or null if it isn't one.</summary>
    public static string? GetUriForConventionalPrefix(string prefix) => prefix switch
    {
        "xsl" => Xslt,
        "fn" => Fn,
        "xml" => Xml,
        "xs" => Schema,
        "xsi" => SchemaInstance,
        "err" => Err,
        "ixsl" => Ixsl,
        "js" => GlobalJs,
        "saxon" => Saxon,
        "vv" => SaxonGeneratedVariable,
        "math" => Math,
        "map" => MapFunctions,
        "array" => ArrayFunctions,
        _ => null,
    };

    /// <summary>
    /// Whether a namespace is reserved: one that users can't define functions or variables in.
    /// </summary>
    public static bool IsReserved(string? uri) =>
        uri is not null
        && (uri == Xslt || uri == Fn || uri == Math || uri == MapFunctions || uri == ArrayFunctions
            || uri == Xml || uri == Schema || uri == SchemaInstance || uri == Err || uri == Xmlns);

    /// <summary>Whether a namespace is reserved in XQuery 3.1.</summary>
    public static bool IsReservedInQuery31(string uri) =>
        uri == Fn || uri == Xml || uri == Schema || uri == SchemaInstance || uri == Math
        || uri == Xquery || uri == MapFunctions || uri == ArrayFunctions;

    /// <summary>
    /// A well-known namespace that a URI looks like a misspelling of, or null: for error
    /// messages.
    /// </summary>
    public static string? FindSimilarNamespace(string candidate)
    {
        foreach (var known in SimilarCandidates)
        {
            if (IsSimilar(candidate, known))
            {
                return known;
            }
        }
        return null;
    }

    // The Java tests these in this order with an if-else chain.
    private static readonly string[] SimilarCandidates =
    [
        Xml, Schema, Xslt, SchemaInstance, Fn, Saxon, ExsltCommon, ExsltMath, ExsltDatesAndTimes,
        ExsltRandom, Xhtml, Err, JavaType, DotNetType,
    ];

    private static bool IsSimilar(string s1, string s2)
    {
        s1 = Whitespace.RemoveAllWhitespace(s1);
        s2 = Whitespace.RemoveAllWhitespace(s2);
        if (string.Equals(s1, s2, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (s1.StartsWith(s2, StringComparison.Ordinal) && s1.Length - s2.Length < 3)
        {
            return true;
        }
        if (s2.StartsWith(s1, StringComparison.Ordinal) && s2.Length - s1.Length < 3)
        {
            return true;
        }
        if (s1.Length > 8 && System.Math.Abs(s2.Length - s1.Length) < 3)
        {
            var diff = 0;
            for (var i = 0; i < s1.Length; i++)
            {
                var c1 = s1[i];
                if (!((i < s2.Length && c1 == s2[i])
                      || (i > 0 && i < s2.Length - 1 && c1 == s2[i - 1])
                      || (i + 1 < s2.Length && c1 == s2[i + 1])))
                {
                    diff++;
                }
            }
            return diff < 3;
        }
        return false;
    }
}
