// Ported from net/sf/saxon/om/NamespaceUri.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections.Concurrent;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>
/// A namespace URI, interned: there's only one <see cref="NamespaceUri"/> for each URI, so they
/// can be compared with <c>==</c>.
/// </summary>
internal sealed class NamespaceUri
{
    // Declared before the constants below, which use it while the class initializes.
    private static readonly ConcurrentDictionary<string, NamespaceUri> StringToNamespaceUri = new();

    private readonly string _stringContent;

    /// <summary>
    /// The namespace URI for a string (trimmed of whitespace; null for the empty namespace),
    /// always the same object for the same URI.
    /// </summary>
    public static NamespaceUri Of(string? content) =>
        StringToNamespaceUri.GetOrAdd(Whitespace.Trim(content ?? string.Empty), static s => new NamespaceUri(s));

    private NamespaceUri(string content)
    {
        _stringContent = content;
        UnicodeString = StringTool.FromCharSequence(content);
    }

    /// <summary>The URI as a .NET string.</summary>
    public override string ToString() => _stringContent;

    /// <summary>The URI as a <see cref="Str.UnicodeString"/> (Java <c>toUnicodeString()</c>).</summary>
    public UnicodeString UnicodeString { get; }

    /// <summary>Whether this is the empty namespace (<see cref="Null"/>).</summary>
    public bool IsEmpty => ReferenceEquals(this, Null);

    /// <summary>A name with no prefix in this namespace.</summary>
    public StructuredQName QName(string localName) => new(string.Empty, this, localName);

    /// <summary>The empty namespace (no namespace)</summary>
    public static readonly NamespaceUri Null = Of("");

    /// <summary>The namespace "http://www.w3.org/XML/1998/namespace".</summary>
    public static readonly NamespaceUri Xml = Of("http://www.w3.org/XML/1998/namespace");

    /// <summary>The namespace "http://www.w3.org/1999/XSL/Transform".</summary>
    public static readonly NamespaceUri Xslt = Of("http://www.w3.org/1999/XSL/Transform");

    /// <summary>The namespace "http://saxon.sf.net/".</summary>
    public static readonly NamespaceUri Saxon = Of("http://saxon.sf.net/");

    /// <summary>The namespace "http://icl.com/saxon".</summary>
    public static readonly NamespaceUri Saxon6 = Of("http://icl.com/saxon");

    /// <summary>The namespace "http://ns.saxonica.com/xslt/export".</summary>
    public static readonly NamespaceUri SaxonXsltExport = Of("http://ns.saxonica.com/xslt/export");

    /// <summary>The namespace "http://www.w3.org/2001/XMLSchema".</summary>
    public static readonly NamespaceUri Schema = Of("http://www.w3.org/2001/XMLSchema");

    /// <summary>The namespace "http://www.w3.org/2001/XMLSchema-instance".</summary>
    public static readonly NamespaceUri SchemaInstance = Of("http://www.w3.org/2001/XMLSchema-instance");

    /// <summary>The namespace "http://www.w3.org/2007/XMLSchema-versioning".</summary>
    public static readonly NamespaceUri SchemaVersioning = Of("http://www.w3.org/2007/XMLSchema-versioning");

    /// <summary>The namespace "http://saxon.sf.net/sql".</summary>
    public static readonly NamespaceUri Sql = Of("http://saxon.sf.net/sql");

    /// <summary>The namespace "http://exslt.org/common".</summary>
    public static readonly NamespaceUri ExsltCommon = Of("http://exslt.org/common");

    /// <summary>The namespace "http://exslt.org/math".</summary>
    public static readonly NamespaceUri ExsltMath = Of("http://exslt.org/math");

    /// <summary>The namespace "http://exslt.org/sets".</summary>
    public static readonly NamespaceUri ExsltSets = Of("http://exslt.org/sets");

    /// <summary>The namespace "http://exslt.org/dates-and-times".</summary>
    public static readonly NamespaceUri ExsltDatesAndTimes = Of("http://exslt.org/dates-and-times");

    /// <summary>The namespace "http://exslt.org/random".</summary>
    public static readonly NamespaceUri ExsltRandom = Of("http://exslt.org/random");

    /// <summary>The namespace "http://www.w3.org/2005/xpath-functions".</summary>
    public static readonly NamespaceUri Fn = Of("http://www.w3.org/2005/xpath-functions");

    /// <summary>The namespace "http://www.w3.org/2010/xslt-xquery-serialization".</summary>
    public static readonly NamespaceUri Output = Of("http://www.w3.org/2010/xslt-xquery-serialization");

    /// <summary>The namespace "http://www.w3.org/2005/xqt-errors".</summary>
    public static readonly NamespaceUri Err = Of("http://www.w3.org/2005/xqt-errors");

    /// <summary>The namespace "http://www.w3.org/2005/xquery-local-functions".</summary>
    public static readonly NamespaceUri Local = Of("http://www.w3.org/2005/xquery-local-functions");

    /// <summary>The namespace "http://www.w3.org/2005/xpath-functions/math".</summary>
    public static readonly NamespaceUri Math = Of("http://www.w3.org/2005/xpath-functions/math");

    /// <summary>The namespace "http://www.w3.org/2005/xpath-functions/map".</summary>
    public static readonly NamespaceUri MapFunctions = Of("http://www.w3.org/2005/xpath-functions/map");

    /// <summary>The namespace "http://www.w3.org/2005/xpath-functions/array".</summary>
    public static readonly NamespaceUri ArrayFunctions = Of("http://www.w3.org/2005/xpath-functions/array");

    /// <summary>The namespace "http://expath.org/ns/binary".</summary>
    public static readonly NamespaceUri ExpathBinary = Of("http://expath.org/ns/binary");

    /// <summary>The namespace "http://expath.org/ns/file".</summary>
    public static readonly NamespaceUri ExpathFile = Of("http://expath.org/ns/file");

    /// <summary>The namespace "http://www.w3.org/1999/xhtml".</summary>
    public static readonly NamespaceUri Xhtml = Of("http://www.w3.org/1999/xhtml");

    /// <summary>The namespace "http://www.w3.org/2000/svg".</summary>
    public static readonly NamespaceUri Svg = Of("http://www.w3.org/2000/svg");

    /// <summary>The namespace "http://www.w3.org/1998/Math/MathML".</summary>
    public static readonly NamespaceUri Mathml = Of("http://www.w3.org/1998/Math/MathML");

    /// <summary>The namespace "http://www.w3.org/2000/xmlns/".</summary>
    public static readonly NamespaceUri Xmlns = Of("http://www.w3.org/2000/xmlns/");

    /// <summary>The namespace "http://www.w3.org/1999/xlink".</summary>
    public static readonly NamespaceUri Xlink = Of("http://www.w3.org/1999/xlink");

    /// <summary>The namespace "http://www.w3.org/2012/xquery".</summary>
    public static readonly NamespaceUri Xquery = Of("http://www.w3.org/2012/xquery");

    /// <summary>The namespace "http://saxon.sf.net/java-type".</summary>
    public static readonly NamespaceUri JavaType = Of("http://saxon.sf.net/java-type");

    /// <summary>The namespace "http://saxon.sf.net/clitype".</summary>
    public static readonly NamespaceUri DotNetType = Of("http://saxon.sf.net/clitype");

    /// <summary>The namespace "http://ns.saxonica.com/anonymous-type".</summary>
    public static readonly NamespaceUri Anonymous = Of("http://ns.saxonica.com/anonymous-type");

    /// <summary>The namespace "http://ns.saxonica.com/schema-component-model".</summary>
    public static readonly NamespaceUri Scm = Of("http://ns.saxonica.com/schema-component-model");

    /// <summary>The namespace "http://saxon.sf.net/jaxp/xpath/om".</summary>
    public static readonly NamespaceUri ObjectModelSaxon = Of("http://saxon.sf.net/jaxp/xpath/om");

    /// <summary>The namespace "http://www.xom.nu/jaxp/xpath/xom".</summary>
    public static readonly NamespaceUri ObjectModelXom = Of("http://www.xom.nu/jaxp/xpath/xom");

    /// <summary>The namespace "http://jdom.org/jaxp/xpath/jdom".</summary>
    public static readonly NamespaceUri ObjectModelJdom = Of("http://jdom.org/jaxp/xpath/jdom");

    /// <summary>The namespace "http://ws.apache.org/jaxp/xpath/axiom".</summary>
    public static readonly NamespaceUri ObjectModelAxiom = Of("http://ws.apache.org/jaxp/xpath/axiom");

    /// <summary>The namespace "http://www.dom4j.org/jaxp/xpath/dom4j".</summary>
    public static readonly NamespaceUri ObjectModelDom4j = Of("http://www.dom4j.org/jaxp/xpath/dom4j");

    /// <summary>The namespace "http://saxon.sf.net/object-model/dotnet/dom".</summary>
    public static readonly NamespaceUri ObjectModelDotNetDom = Of("http://saxon.sf.net/object-model/dotnet/dom");

    /// <summary>The namespace "http://saxon.sf.net/object-model/domino".</summary>
    public static readonly NamespaceUri ObjectModelDomino = Of("http://saxon.sf.net/object-model/domino");

    /// <summary>The namespace "http://saxon.sf.net/generated-variable".</summary>
    public static readonly NamespaceUri SaxonGeneratedVariable = Of("http://saxon.sf.net/generated-variable");

    /// <summary>The namespace "http://saxon.sf.net/ns/configuration".</summary>
    public static readonly NamespaceUri SaxonConfiguration = Of("http://saxon.sf.net/ns/configuration");

    /// <summary>The namespace "http://expath.org/ns/zip".</summary>
    public static readonly NamespaceUri ExpathZip = Of("http://expath.org/ns/zip");

    /// <summary>The namespace "http://saxonica.com/ns/globalJS".</summary>
    public static readonly NamespaceUri GlobalJs = Of("http://saxonica.com/ns/globalJS");

    /// <summary>The namespace "http://php.net/xsl".</summary>
    public static readonly NamespaceUri Php = Of("http://php.net/xsl");

    /// <summary>The namespace "http://saxonica.com/ns/interactiveXSLT".</summary>
    public static readonly NamespaceUri Ixsl = Of("http://saxonica.com/ns/interactiveXSLT");

    /// <summary>The namespace URI for a conventional prefix, or null if it isn't one.</summary>
    public static NamespaceUri? GetUriForConventionalPrefix(string prefix) => prefix switch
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
    public static bool IsReserved(NamespaceUri uri) =>
        uri != Null
        && (uri == Xslt || uri == Fn || uri == Math || uri == MapFunctions || uri == ArrayFunctions
            || uri == Xml || uri == Schema || uri == SchemaInstance || uri == Err || uri == Xmlns);

    /// <summary>Whether a namespace is reserved in XQuery 3.1.</summary>
    public static bool IsReservedInQuery31(NamespaceUri uri) =>
        uri == Fn || uri == Xml || uri == Schema || uri == SchemaInstance || uri == Math
        || uri == Xquery || uri == MapFunctions || uri == ArrayFunctions;
}
