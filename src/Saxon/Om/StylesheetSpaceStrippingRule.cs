// Ported from net/sf/saxon/om/StylesheetSpaceStrippingRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// The rule for stripping whitespace in a stylesheet: whitespace text is kept in
/// <c>xsl:text</c>, always removed in elements such as <c>xsl:choose</c> and
/// <c>xsl:apply-templates</c>, and otherwise removed unless <c>xml:space="preserve"</c>.
/// (Java <c>StylesheetSpaceStrippingRule</c>.)
/// </summary>
internal class StylesheetSpaceStrippingRule : ISpaceStrippingRule
{
    private static readonly int[] Specials = MakeSpecials();

    private static int[] MakeSpecials()
    {
        int[] specials =
        [
            StandardNames.XslAnalyzeString,
            StandardNames.XslApplyImports,
            StandardNames.XslApplyTemplates,
            StandardNames.XslAttributeSet,
            StandardNames.XslCallTemplate,
            StandardNames.XslCharacterMap,
            StandardNames.XslChoose,
            StandardNames.XslEvaluate,
            StandardNames.XslMerge,
            StandardNames.XslMergeSource,
            StandardNames.XslNextIteration,
            StandardNames.XslNextMatch,
            StandardNames.XslStylesheet,
            StandardNames.XslTransform,
        ];
        Array.Sort(specials);
        return specials;
    }

    private readonly NamePool _namePool;

    /// <summary>A rule using a name pool to find elements' fingerprints.</summary>
    public StylesheetSpaceStrippingRule(NamePool pool)
    {
        _namePool = pool;
    }

    /// <inheritdoc/>
    public int IsSpacePreserving(INodeName nodeName, ISchemaType? schemaType)
    {
        var fingerprint = nodeName.ObtainFingerprint(_namePool);
        if (fingerprint == (StandardNames.XslText & NamePool.FpMask))
        {
            return Stripper.AlwaysPreserve;
        }
        if (Array.BinarySearch(Specials, fingerprint) >= 0)
        {
            return Stripper.AlwaysStrip;
        }
        return Stripper.StripDefault;
    }

    /// <summary>A stripper using this rule.</summary>
    public ProxyReceiver? MakeStripper(IReceiver nextReceiver) => new Stripper(this, nextReceiver);
}
