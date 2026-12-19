// Ported from net/sf/saxon/functions/SystemProperty.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>XSLT's <c>system-property()</c>.</summary>
/// <remarks>
/// A name in no namespace gives the value of a Java system property in the Java (when
/// external functions are allowed); .NET has no system properties, so here it gives "".
/// </remarks>
internal class SystemProperty : SystemFunction
{
    /// <summary>
    /// A literal for the value of a property that can't change between compile time and run
    /// time, when the name is a literal and the target edition is this one.
    /// </summary>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0] is StringLiteral literal &&
            visitor.StaticContext.PackageData.TargetEdition == visitor.Configuration.EditionCode)
        {
            try
            {
                var qName = StructuredQName.FromLexicalQName(literal.Stringify(), false, StructuredQName.Qupl, RetainedStaticContext);
                if (qName.HasUri(NamespaceUri.Xslt))
                {
                    var local = qName.LocalPart;
                    if (local is "version" or "vendor" or "vendor-url" or "product-name" or "product-version"
                        or "supports-backwards-compatibility" or "xpath-version" or "xsd-version")
                    {
                        return new StringLiteral(GetProperty(NamespaceConstant.Xslt, local, RetainedStaticContext));
                    }
                }
            }
            catch (XPathException)
            {
                // leave it to run time
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var name = arguments[0].Head()!.StringValue;
        try
        {
            var qName = StructuredQName.FromLexicalQName(name, false, StructuredQName.Qupl, RetainedStaticContext);
            return new StringValue(GetProperty(qName.NamespaceUri.ToString(), qName.LocalPart, RetainedStaticContext));
        }
        catch (XPathException err)
        {
            throw new XPathException("Invalid system property name. " + err.Message, "XTDE1390", context);
        }
    }

    /// <summary>"yes" or "no".</summary>
    public static string YesOrNo(bool whatever) => whatever ? "yes" : "no";

    /// <summary>The value of a system property.</summary>
    /// <param name="uri">The namespace of the property's name.</param>
    /// <param name="local">The local part of its name.</param>
    /// <param name="rsc">The static context of the call.</param>
    public static string GetProperty(string uri, string local, RetainedStaticContext rsc)
    {
        if (rsc is null)
        {
            throw new ArgumentNullException(nameof(rsc));
        }
        var config = rsc.Configuration;
        var edition = rsc.PackageData.TargetEdition;
        var is40 = rsc.PackageData.HostLanguageVersion == 40;
        if (uri == NamespaceConstant.Xslt)
        {
            return local switch
            {
                "version" => is40 ? "4.0" : "3.0",
                "vendor" => SaxonVersion.ProductVendor,
                "vendor-url" => SaxonVersion.WebSiteAddress,
                "product-name" => SaxonVersion.ProductName,
                "product-version" => SaxonVersion.ProductVariantAndVersion(edition),
                "is-schema-aware" => YesOrNo(rsc.PackageData.IsSchemaAware),
                "supports-serialization" => "yes",
                "supports-backwards-compatibility" => "yes",
                "supports-namespace-axis" => "yes",
                // Streaming needs Saxon-EE.
                "supports-streaming" => "no",
                "supports-dynamic-evaluation" => YesOrNo(!config.DisableXslEvaluate),
                "supports-higher-order-functions" => "yes",
                "xpath-version" => is40 ? "4.0" : "3.1",
                "xsd-version" => config.XsdVersion == Configuration.Xsd10 ? "1.0" : "1.1",
                _ => "",
            };
        }
        // The Java gives a Java system property for a name in no namespace; .NET has none.
        return "";
    }
}
