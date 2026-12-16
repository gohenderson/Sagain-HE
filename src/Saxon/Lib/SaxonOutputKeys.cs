// Ported from net/sf/saxon/lib/SaxonOutputKeys.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Lib;

/// <summary>
/// The names of serialization parameters beyond JAXP's <see cref="OutputKeys"/>: the newer
/// standard ones, and Saxon's own (in Clark notation, in Saxon's namespace).
/// </summary>
internal static class SaxonOutputKeys
{
#pragma warning disable CS1591 // each constant is the parameter it names
    public const string SaxonXQueryMethod = "Q{http://saxon.sf.net/}xquery";
    public const string SaxonBase64BinaryMethod = "Q{http://saxon.sf.net/}base64Binary";
    public const string SaxonHexBinaryMethod = "Q{http://saxon.sf.net/}hexBinary";
    public const string SaxonXmlToJsonMethod = "Q{http://saxon.sf.net/}xml-to-json";
    public const string AllowDuplicateNames = "allow-duplicate-names";
    public const string EscapeSolidus = "escape-solidus";
    public const string BuildTree = "build-tree";
    public const string IndentSpaces = "{http://saxon.sf.net/}indent-spaces";
    public const string InternalDtdSubset = "{http://saxon.sf.net/}internal-dtd-subset";
    public const string LineLength = "{http://saxon.sf.net/}line-length";
    public const string SingleQuotes = "{http://saxon.sf.net/}single-quotes";
    public const string SuppressIndentation = "suppress-indentation";
    public const string HtmlVersion = "html-version";
    public const string ItemSeparator = "item-separator";
    public const string JsonLines = "json-lines";
    public const string JsonNodeOutputMethod = "json-node-output-method";
    public const string AttributeOrder = "{http://saxon.sf.net/}attribute-order";
    public const string Canonical = "canonical";
    public const string PropertyOrder = "{http://saxon.sf.net/}property-order";
    public const string DoubleSpace = "{http://saxon.sf.net/}double-space";
    public const string Newline = "{http://saxon.sf.net/}newline";
    public const string SpecVersion = "{http://saxon.sf.net/}spec-version";
    public const string UseCharacterMaps = "use-character-maps";
    public const string IncludeContentType = "include-content-type";
    public const string UndeclarePrefixes = "undeclare-prefixes";
    public const string EscapeUriAttributes = "escape-uri-attributes";
    public const string CharacterRepresentation = "{http://saxon.sf.net/}character-representation";
    public const string NextInChain = "{http://saxon.sf.net/}next-in-chain";
    public const string NextInChainBaseUri = "{http://saxon.sf.net/}next-in-chain-base-uri";
    public const string ParameterDocument = "parameter-document";
    public const string ParameterDocumentBaseUri = "{http://saxon.sf.net/}parameter-document-base-uri";
    public const string ByteOrderMark = "byte-order-mark";
    public const string NormalizationForm = "normalization-form";
    public const string RecognizeBinary = "{http://saxon.sf.net/}recognize-binary";
    public const string RequireWellFormed = "{http://saxon.sf.net/}require-well-formed";
    public const string SupplySourceLocator = "{http://saxon.sf.net/}supply-source-locator";
    public const string Wrap = "{http://saxon.sf.net/}wrap-result-sequence";
    public const string ConditionalCdata = "{http://saxon.sf.net/}conditional-cdata";
    public const string Unfailing = "{http://saxon.sf.net/}unfailing";
#pragma warning restore CS1591

    /// <summary>
    /// Turns a whitespace-separated list of element names into a list of EQNames, each after a
    /// space, resolving lexical QNames' prefixes.
    /// </summary>
    /// <param name="value">The list.</param>
    /// <param name="nsResolver">Resolves prefixes, or null to leave the names as they are.</param>
    /// <param name="useDefaultNS">Whether an unprefixed name is in the default namespace.</param>
    /// <param name="prevalidated">Whether the names are already EQNames.</param>
    /// <param name="allowStar">Whether <c>*</c> is allowed.</param>
    /// <param name="errorCode">The error code for a name that isn't valid.</param>
    /// <exception cref="XPathException">A name isn't valid, or its prefix isn't declared.</exception>
    public static string ParseListOfNodeNames(
        string value, INamespaceResolver? nsResolver, bool useDefaultNS, bool prevalidated, bool allowStar, string errorCode)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var s = new StringBuilder();
        foreach (var displayname in value.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (allowStar && displayname == "*")
            {
                s.Append(' ').Append(displayname);
            }
            else if (prevalidated || nsResolver is null)
            {
                s.Append(' ').Append(displayname);
            }
            else if (displayname.StartsWith("Q{", StringComparison.Ordinal))
            {
                s.Append(' ').Append(displayname);
            }
            else
            {
                try
                {
                    var parts = NameChecker.GetQNameParts(displayname);
                    var muri = nsResolver.GetUriForPrefix(parts[0], useDefaultNS)
                        ?? throw new XPathException("Namespace prefix '" + parts[0] + "' has not been declared", errorCode);
                    s.Append(" Q{").Append(muri).Append('}').Append(parts[1]);
                }
                catch (QNameException err)
                {
                    throw new XPathException("Invalid QName. " + err.Message, errorCode);
                }
            }
        }
        return s.ToString();
    }

    /// <summary>Whether a parameter's value keeps its whitespace (item-separator and newline).</summary>
    /// <param name="key">The parameter's name.</param>
    public static bool IsUnstrippedProperty(string key) => key is ItemSeparator or Newline;

    /// <summary>Whether html-version is 5, for the xhtml method.</summary>
    /// <param name="properties">The parameters.</param>
    public static bool IsXhtmlHtmlVersion5(OutputProperties properties)
    {
        var htmlVersion = (properties ?? throw new ArgumentNullException(nameof(properties))).GetProperty(HtmlVersion);
        return htmlVersion is not null && IsFive(htmlVersion);
    }

    /// <summary>Whether html-version (or else version) is 5, for the html method; true if neither is set.</summary>
    /// <param name="properties">The parameters.</param>
    public static bool IsHtmlVersion5(OutputProperties properties)
    {
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        var htmlVersion = properties.GetProperty(HtmlVersion) ?? properties.GetProperty(OutputKeys.Version);
        return htmlVersion is null || IsFive(htmlVersion); // HTML5 is the default since Saxon 10
    }

    private static bool IsFive(string version)
    {
        try
        {
            return BigDecimalValue.Parse(version).CompareTo(5) == 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Whether build-tree is yes, or (if it isn't set) the method isn't json or adaptive.</summary>
    /// <param name="properties">The parameters.</param>
    public static bool IsBuildTree(OutputProperties properties)
    {
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        var buildTreeProperty = properties.GetProperty(BuildTree);
        if (buildTreeProperty is not null)
        {
            return buildTreeProperty == "yes";
        }
        var method = properties.GetProperty(OutputKeys.Method);
        return !(method is "json" or "adaptive");
    }
}
