// New in the port: SaxonCS's Saxon.Api.NamespaceConstant, over the engine's Sagain.Lib.NamespaceConstant.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>
/// Namespace URIs that Saxon knows, with the names SaxonCS gives them. The engine's fuller list is
/// <see cref="Sagain.Lib.NamespaceConstant"/>.
/// </summary>
public static class NamespaceConstant
{
#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS

    /// <summary>The null namespace: an empty string.</summary>
    public static readonly string NULL = Sagain.Lib.NamespaceConstant.Null;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Anonymous"/>.</summary>
    public const string ANONYMOUS = Sagain.Lib.NamespaceConstant.Anonymous;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.ArrayFunctions"/>.</summary>
    public const string ARRAY = Sagain.Lib.NamespaceConstant.ArrayFunctions;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.CodepointCollationUri"/>.</summary>
    public const string CODEPOINT_COLLATION_URI = Sagain.Lib.NamespaceConstant.CodepointCollationUri;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Err"/>.</summary>
    public const string ERR = Sagain.Lib.NamespaceConstant.Err;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.ExpathZip"/>.</summary>
    public const string EXPATH_ZIP = Sagain.Lib.NamespaceConstant.ExpathZip;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.ExsltCommon"/>.</summary>
    public const string EXSLT_COMMON = Sagain.Lib.NamespaceConstant.ExsltCommon;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Fn"/>.</summary>
    public const string FN = Sagain.Lib.NamespaceConstant.Fn;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Html5CaseBlindCollationUri"/>.</summary>
    public const string HTML5_CASE_BLIND_COLLATION_URI = Sagain.Lib.NamespaceConstant.Html5CaseBlindCollationUri;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Local"/>.</summary>
    public const string LOCAL = Sagain.Lib.NamespaceConstant.Local;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.MapFunctions"/>.</summary>
    public const string MAP = Sagain.Lib.NamespaceConstant.MapFunctions;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Math"/>.</summary>
    public const string MATH = Sagain.Lib.NamespaceConstant.Math;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Mathml"/>.</summary>
    public const string MATHML = Sagain.Lib.NamespaceConstant.Mathml;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Output"/>.</summary>
    public const string OUTPUT = Sagain.Lib.NamespaceConstant.Output;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Saxon"/>.</summary>
    public const string SAXON = Sagain.Lib.NamespaceConstant.Saxon;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.SaxonConfiguration"/>.</summary>
    public const string SAXON_CONFIGURATION = Sagain.Lib.NamespaceConstant.SaxonConfiguration;

    /// <summary>The namespace URI <c>http://saxon.sf.net/generated-global-variable</c>.</summary>
    public const string SAXON_GENERATED_GLOBAL = "http://saxon.sf.net/generated-global-variable";

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.SaxonXsltExport"/>.</summary>
    public const string SAXON_XSLT_EXPORT = Sagain.Lib.NamespaceConstant.SaxonXsltExport;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Schema"/>.</summary>
    public const string SCHEMA = Sagain.Lib.NamespaceConstant.Schema;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.SchemaInstance"/>.</summary>
    public const string SCHEMA_INSTANCE = Sagain.Lib.NamespaceConstant.SchemaInstance;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.SchemaVersioning"/>.</summary>
    public const string SCHEMA_VERSIONING = Sagain.Lib.NamespaceConstant.SchemaVersioning;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Scm"/>.</summary>
    public const string SCM = Sagain.Lib.NamespaceConstant.Scm;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Sql"/>.</summary>
    public const string SQL = Sagain.Lib.NamespaceConstant.Sql;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Svg"/>.</summary>
    public const string SVG = Sagain.Lib.NamespaceConstant.Svg;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Xhtml"/>.</summary>
    public const string XHTML = Sagain.Lib.NamespaceConstant.Xhtml;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Xlink"/>.</summary>
    public const string XLINK = Sagain.Lib.NamespaceConstant.Xlink;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Xml"/>.</summary>
    public const string XML = Sagain.Lib.NamespaceConstant.Xml;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Xmlns"/>.</summary>
    public const string XMLNS = Sagain.Lib.NamespaceConstant.Xmlns;

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Xquery"/>.</summary>
    public const string XQUERY = Sagain.Lib.NamespaceConstant.Xquery;

    /// <summary>The namespace URI <c>http://www.w3.org/2011/xquery-options</c>.</summary>
    public const string XQUERY_OPTIONS = "http://www.w3.org/2011/xquery-options";

    /// <summary>The namespace URI <see cref="Sagain.Lib.NamespaceConstant.Xslt"/>.</summary>
    public const string XSLT = Sagain.Lib.NamespaceConstant.Xslt;
#pragma warning restore CA1707, IDE1006

    /// <summary>
    /// Whether a namespace is reserved: one that can't be used for user-defined functions and
    /// variables in XSLT and XQuery.
    /// </summary>
    /// <param name="uri">The namespace URI.</param>
    public static bool IsReserved(string? uri) => Sagain.Lib.NamespaceConstant.IsReserved(uri);

    /// <summary>Whether a namespace is reserved in XQuery 3.1.</summary>
    /// <param name="uri">The namespace URI.</param>
    public static bool IsReservedInQuery31(string uri) => Sagain.Lib.NamespaceConstant.IsReservedInQuery31(uri);
}
