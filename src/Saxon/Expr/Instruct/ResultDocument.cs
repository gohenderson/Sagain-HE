// Ported from net/sf/saxon/expr/instruct/ResultDocument.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Expr.Instruct;

/// <summary>
/// XSLT's <c>xsl:result-document</c>. Only its static methods that set serialization
/// parameters are ported so far, for <c>fn:serialize</c>; the instruction comes with XSLT.
/// </summary>
public static class ResultDocument
{
    /// <summary>
    /// Validates and sets a serialization parameter given as a string (an attribute of
    /// xsl:output, or the value attribute of an element in output:serialization-parameters).
    /// </summary>
    /// <param name="details">The parameters to set it in.</param>
    /// <param name="uri">The parameter's namespace (empty for a standard one).</param>
    /// <param name="lname">The parameter's local name.</param>
    /// <param name="value">The value.</param>
    /// <param name="nsResolver">Resolves prefixes in the value, or null.</param>
    /// <param name="prevalidated">Whether the value is known to be valid.</param>
    /// <param name="config">The configuration.</param>
    /// <exception cref="XPathException">The value isn't valid (SEPM0016), or the parameter isn't known (XQST0109).</exception>
    public static void SetSerializationProperty(OutputProperties details, NamespaceUri uri, string lname,
        string value, INamespaceResolver? nsResolver, bool prevalidated, Configuration config)
    {
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (lname is null)
        {
            throw new ArgumentNullException(nameof(lname));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var sf = config.SerializerFactory;
        var clarkName = lname;
        if (!uri.IsEmpty)
        {
            clarkName = "{" + uri + "}" + lname;
        }
        if (!uri.IsEmpty && !NamespaceUri.Saxon.Equals(uri))
        {
            details.SetProperty('{' + uri.ToString() + '}' + lname, value);
            return;
        }
        switch (clarkName)
        {
            case "method":
                value = Whitespace.Trim(value);
                if (value.StartsWith("Q{}", StringComparison.Ordinal) && value.Length > 3)
                {
                    value = value.Substring(3);
                }
                if (value is "xml" or "html" or "text" or "xhtml" or "json" or "adaptive"
                    || prevalidated || value.StartsWith("{", StringComparison.Ordinal))
                {
                    details.SetProperty(OutputKeys.Method, value);
                }
                else if (value.StartsWith("Q{", StringComparison.Ordinal))
                {
                    details.SetProperty(OutputKeys.Method, value.Substring(1));
                }
                else
                {
                    string[] parts;
                    try
                    {
                        parts = NameChecker.GetQNameParts(value);
                    }
                    catch (QNameException e)
                    {
                        throw new XPathException("Invalid method name. " + e.Message).WithErrorCode("SEPM0016").AsStaticError();
                    }
                    var prefix = parts[0];
                    if (prefix.Length == 0)
                    {
                        throw new XPathException("method must be xml, html, xhtml, text, json, adaptive, or a prefixed name")
                            .WithErrorCode("SEPM0016").AsStaticError();
                    }
                    if (nsResolver is not null)
                    {
                        var muri = nsResolver.GetUriForPrefix(prefix, false)
                            ?? throw new XPathException("Namespace prefix '" + prefix + "' has not been declared")
                                .WithErrorCode("SEPM0016").AsStaticError();
                        details.SetProperty(OutputKeys.Method, '{' + muri.ToString() + '}' + parts[1]);
                    }
                    else
                    {
                        details.SetProperty(OutputKeys.Method, value);
                    }
                }
                break;
            case "use-character-maps":
                // the use-character-maps attribute is always prevalidated
                details.SetProperty(SaxonOutputKeys.UseCharacterMaps,
                    (details.GetProperty(SaxonOutputKeys.UseCharacterMaps) ?? "") + value);
                break;
            case "cdata-section-elements":
            case "suppress-indentation":
            case SaxonOutputKeys.DoubleSpace:
                ProcessListOfNodeNames(details, clarkName, value, nsResolver, true, prevalidated, false);
                break;
            case SaxonOutputKeys.AttributeOrder:
                ProcessListOfNodeNames(details, clarkName, value, nsResolver, false, prevalidated, true);
                break;
            case SaxonOutputKeys.NextInChain:
                break;
            default:
                if (clarkName == "output-version")
                {
                    clarkName = "version";
                }
                if (!prevalidated)
                {
                    try
                    {
                        if (!SaxonOutputKeys.IsUnstrippedProperty(clarkName))
                        {
                            value = Whitespace.Trim(value);
                        }
                        value = sf.CheckOutputProperty(clarkName, value)!;
                    }
                    catch (XPathException err)
                    {
                        err.MaybeSetErrorCode("SEPM0016");
                        throw;
                    }
                }
                details.SetProperty(clarkName, value);
                break;
        }
    }

    private static void ProcessListOfNodeNames(OutputProperties details, string key, string value,
        INamespaceResolver? nsResolver, bool useDefaultNS, bool prevalidated, bool allowStar)
    {
        var existing = details.GetProperty(key) ?? "";
        var s = SaxonOutputKeys.ParseListOfNodeNames(value, nsResolver, useDefaultNS, prevalidated, allowStar, "SEPM0016");
        details.SetProperty(key, existing + s);
    }
}
