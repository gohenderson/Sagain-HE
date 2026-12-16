// New in the port: SaxonCS's Saxon.Api.NamespaceConstant, over the engine's Saxon.Lib.NamespaceConstant.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>
/// Namespace URIs that Saxon knows, with the names SaxonCS gives them. The engine's fuller list is
/// <see cref="Saxon.Lib.NamespaceConstant"/>.
/// </summary>
public static class NamespaceConstant
{
#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS

    /// <summary>The null namespace: an empty string.</summary>
    public static readonly string NULL = Saxon.Lib.NamespaceConstant.Null;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Anonymous"/>.</summary>
    public const string ANONYMOUS = Saxon.Lib.NamespaceConstant.Anonymous;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.ArrayFunctions"/>.</summary>
    public const string ARRAY = Saxon.Lib.NamespaceConstant.ArrayFunctions;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.CodepointCollationUri"/>.</summary>
    public const string CODEPOINT_COLLATION_URI = Saxon.Lib.NamespaceConstant.CodepointCollationUri;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Err"/>.</summary>
    public const string ERR = Saxon.Lib.NamespaceConstant.Err;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.ExpathZip"/>.</summary>
    public const string EXPATH_ZIP = Saxon.Lib.NamespaceConstant.ExpathZip;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.ExsltCommon"/>.</summary>
    public const string EXSLT_COMMON = Saxon.Lib.NamespaceConstant.ExsltCommon;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Fn"/>.</summary>
    public const string FN = Saxon.Lib.NamespaceConstant.Fn;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Html5CaseBlindCollationUri"/>.</summary>
    public const string HTML5_CASE_BLIND_COLLATION_URI = Saxon.Lib.NamespaceConstant.Html5CaseBlindCollationUri;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Local"/>.</summary>
    public const string LOCAL = Saxon.Lib.NamespaceConstant.Local;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.MapFunctions"/>.</summary>
    public const string MAP = Saxon.Lib.NamespaceConstant.MapFunctions;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Math"/>.</summary>
    public const string MATH = Saxon.Lib.NamespaceConstant.Math;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Mathml"/>.</summary>
    public const string MATHML = Saxon.Lib.NamespaceConstant.Mathml;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Output"/>.</summary>
    public const string OUTPUT = Saxon.Lib.NamespaceConstant.Output;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Saxon"/>.</summary>
    public const string SAXON = Saxon.Lib.NamespaceConstant.Saxon;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.SaxonConfiguration"/>.</summary>
    public const string SAXON_CONFIGURATION = Saxon.Lib.NamespaceConstant.SaxonConfiguration;

    /// <summary>The namespace URI <c>http://saxon.sf.net/generated-global-variable</c>.</summary>
    public const string SAXON_GENERATED_GLOBAL = "http://saxon.sf.net/generated-global-variable";

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.SaxonXsltExport"/>.</summary>
    public const string SAXON_XSLT_EXPORT = Saxon.Lib.NamespaceConstant.SaxonXsltExport;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Schema"/>.</summary>
    public const string SCHEMA = Saxon.Lib.NamespaceConstant.Schema;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.SchemaInstance"/>.</summary>
    public const string SCHEMA_INSTANCE = Saxon.Lib.NamespaceConstant.SchemaInstance;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.SchemaVersioning"/>.</summary>
    public const string SCHEMA_VERSIONING = Saxon.Lib.NamespaceConstant.SchemaVersioning;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Scm"/>.</summary>
    public const string SCM = Saxon.Lib.NamespaceConstant.Scm;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Sql"/>.</summary>
    public const string SQL = Saxon.Lib.NamespaceConstant.Sql;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Svg"/>.</summary>
    public const string SVG = Saxon.Lib.NamespaceConstant.Svg;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Xhtml"/>.</summary>
    public const string XHTML = Saxon.Lib.NamespaceConstant.Xhtml;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Xlink"/>.</summary>
    public const string XLINK = Saxon.Lib.NamespaceConstant.Xlink;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Xml"/>.</summary>
    public const string XML = Saxon.Lib.NamespaceConstant.Xml;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Xmlns"/>.</summary>
    public const string XMLNS = Saxon.Lib.NamespaceConstant.Xmlns;

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Xquery"/>.</summary>
    public const string XQUERY = Saxon.Lib.NamespaceConstant.Xquery;

    /// <summary>The namespace URI <c>http://www.w3.org/2011/xquery-options</c>.</summary>
    public const string XQUERY_OPTIONS = "http://www.w3.org/2011/xquery-options";

    /// <summary>The namespace URI <see cref="Saxon.Lib.NamespaceConstant.Xslt"/>.</summary>
    public const string XSLT = Saxon.Lib.NamespaceConstant.Xslt;
#pragma warning restore CA1707, IDE1006

    /// <summary>
    /// Whether a namespace is reserved: one that can't be used for user-defined functions and
    /// variables in XSLT and XQuery.
    /// </summary>
    /// <param name="uri">The namespace URI.</param>
    public static bool IsReserved(string? uri) => Saxon.Lib.NamespaceConstant.IsReserved(uri);

    /// <summary>Whether a namespace is reserved in XQuery 3.1.</summary>
    /// <param name="uri">The namespace URI.</param>
    public static bool IsReservedInQuery31(string uri) => Saxon.Lib.NamespaceConstant.IsReservedInQuery31(uri);
}
