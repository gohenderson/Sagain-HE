// Ported from net/sf/saxon/functions/ElementAvailable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>XSLT's <c>element-available()</c>.</summary>
internal class ElementAvailable : SystemFunction
{
    /// <summary>Whether a name (as a fingerprint) is the name of an XSLT 3.0 element.</summary>
    /// <param name="fp">The fingerprint.</param>
    public static bool IsXslt30Element(int fp) => fp is
        StandardNames.XslAccept or StandardNames.XslAccumulator or StandardNames.XslAccumulatorRule or
            StandardNames.XslAnalyzeString or StandardNames.XslApplyImports or
            StandardNames.XslApplyTemplates or StandardNames.XslAssert or StandardNames.XslAttribute or
            StandardNames.XslAttributeSet or StandardNames.XslBreak or StandardNames.XslCallTemplate or
            StandardNames.XslCatch or StandardNames.XslCharacterMap or StandardNames.XslChoose or
            StandardNames.XslComment or StandardNames.XslContextItem or StandardNames.XslCopy or
            StandardNames.XslCopyOf or StandardNames.XslDecimalFormat or StandardNames.XslDocument or
            StandardNames.XslElement or StandardNames.XslEvaluate or StandardNames.XslExpose or
            StandardNames.XslFallback or StandardNames.XslForEach or StandardNames.XslForEachGroup or
            StandardNames.XslFork or StandardNames.XslFunction or StandardNames.XslGlobalContextItem or
            StandardNames.XslIf or StandardNames.XslImport or StandardNames.XslImportSchema or
            StandardNames.XslInclude or StandardNames.XslItemType or StandardNames.XslIterate or
            StandardNames.XslKey or StandardNames.XslMap or StandardNames.XslMapEntry or
            StandardNames.XslMatchingSubstring or StandardNames.XslMerge or
            StandardNames.XslMergeAction or StandardNames.XslMergeKey or StandardNames.XslMergeSource or
            StandardNames.XslMessage or StandardNames.XslMode or StandardNames.XslNamespace or
            StandardNames.XslNamespaceAlias or StandardNames.XslNextIteration or
            StandardNames.XslNextMatch or StandardNames.XslNonMatchingSubstring or
            StandardNames.XslNumber or StandardNames.XslOnCompletion or StandardNames.XslOnEmpty or
            StandardNames.XslOnNonEmpty or StandardNames.XslOtherwise or StandardNames.XslOutput or
            StandardNames.XslOutputCharacter or StandardNames.XslOverride or StandardNames.XslPackage or
            StandardNames.XslParam or StandardNames.XslPerformSort or StandardNames.XslPreserveSpace or
            StandardNames.XslProcessingInstruction or StandardNames.XslResultDocument or
            StandardNames.XslSelect or StandardNames.XslSequence or StandardNames.XslSort or
            StandardNames.XslSourceDocument or StandardNames.XslStripSpace or
            StandardNames.XslStylesheet or StandardNames.XslSwitch or StandardNames.XslTemplate or
            StandardNames.XslText or StandardNames.XslTransform or StandardNames.XslTry or
            StandardNames.XslUsePackage or StandardNames.XslValueOf or StandardNames.XslVariable or
            StandardNames.XslWhen or StandardNames.XslWherePopulated or StandardNames.XslWithParam;

    /// <summary>Whether a name (as a fingerprint) is the name of an XSLT 4.0 element.</summary>
    /// <param name="fp">The fingerprint.</param>
    public static bool IsXslt40Element(int fp) =>
        IsXslt30Element(fp)
        || fp == StandardNames.XslArray
        || fp == StandardNames.XslArrayMember
        || fp == StandardNames.XslNote
        || fp == StandardNames.XslRecord
        || fp == StandardNames.XslSelect;

    /// <summary>The call's special properties: asking about <c>xsl:evaluate</c> depends on the run-time environment.</summary>
    public override int GetSpecialProperties(Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        try
        {
            if (arguments[0] is StringLiteral literal)
            {
                var elem = GetElementName(literal.Stringify());
                if (elem.HasUri(NamespaceUri.Xslt) && elem.LocalPart == "evaluate")
                {
                    return base.GetSpecialProperties(arguments) | StaticProperty.DependsOnRuntimeEnvironment;
                }
            }
        }
        catch (XPathException)
        {
            // ignore: the error is reported at run time
        }
        return base.GetSpecialProperties(arguments);
    }

    private bool IsElementAvailable(string lexicalName, string targetEdition, IXPathContext context)
    {
        var qName = GetElementName(lexicalName);
        if (qName.HasUri(NamespaceUri.Xslt))
        {
            var fp = context.Configuration.NamePool.GetFingerprint(NamespaceUri.Xslt, qName.LocalPart);
            var xsltVersion = RetainedStaticContext.PackageData.HostLanguageVersion;
            if (fp == StandardNames.XslEvaluate)
            {
                return !context.Configuration.DisableXslEvaluate;
            }
            if (fp == StandardNames.XslImportSchema)
            {
                // Needs Saxon-EE.
                return false;
            }
            return xsltVersion == 40 ? IsXslt40Element(fp) : IsXslt30Element(fp);
        }
        // Saxon-HE has no extension elements (Java Configuration.isExtensionElementAvailable).
        return false;
    }

    private StructuredQName GetElementName(string lexicalName)
    {
        try
        {
            if (NameChecker.IsValidNCName(lexicalName))
            {
                var uri = RetainedStaticContext.GetUriForPrefix("", true) ?? NamespaceUri.Null;
                return new StructuredQName("", uri, lexicalName);
            }
            return StructuredQName.FromLexicalQName(lexicalName, false, StructuredQName.Qupl, RetainedStaticContext);
        }
        catch (XPathException e)
        {
            throw new XPathException("Invalid element name passed to element-available(): " + e.Message, "XTDE1440");
        }
    }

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
        var lexicalQName = arguments[0].Head()!.StringValue;
        return BooleanValue.Get(IsElementAvailable(lexicalQName, RetainedStaticContext.PackageData.TargetEdition, context));
    }
}
