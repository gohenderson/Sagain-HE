// Ported from net/sf/saxon/s9api/WhitespaceStrippingPolicy.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Om;
using Sagain.Style;
using Sagain.Type;

namespace Sagain.Api;

/// <summary>Which whitespace text nodes a <see cref="DocumentBuilder"/> strips when it builds a tree.</summary>
/// <remarks>
/// <see cref="StripIgnorable"/> strips whitespace that a DTD or schema says is ignorable; the port's
/// parser doesn't validate, so it strips nothing (as <see cref="IgnorableSpaceStrippingRule"/> says).
/// </remarks>
public sealed class WhitespacePolicy
{
    // Java's Whitespace.NONE, IGNORABLE, ALL, UNSPECIFIED and XSLT.
    internal const int PolicyNone = 0;
    internal const int PolicyIgnorable = 1;
    internal const int PolicyAll = 2;
    internal const int PolicyUnspecified = 3;
    internal const int PolicyXslt = 4;

    private readonly int _policy;
    private ISpaceStrippingRule? _stripperRules;

    /// <summary>No whitespace is stripped.</summary>
    public static readonly WhitespacePolicy PreserveAll = new(PolicyNone);

    /// <summary>Whitespace in element-only content (as a DTD or schema says) is stripped.</summary>
    public static readonly WhitespacePolicy StripIgnorable = new(PolicyIgnorable);

    /// <summary>All whitespace text nodes are stripped, except within <c>xml:space="preserve"</c>.</summary>
    public static readonly WhitespacePolicy StripAll = new(PolicyAll);

    /// <summary>No policy is given: the default applies.</summary>
    public static readonly WhitespacePolicy Unspecified = new(PolicyUnspecified);

    /// <summary>
    /// A policy that strips whitespace text nodes in the elements a test picks, and keeps them
    /// in the others (<c>xml:space</c> is respected).
    /// </summary>
    /// <param name="elementTest">Whether to strip whitespace in an element, by its name.</param>
    public static WhitespacePolicy MakeCustomPolicy(Predicate<QName> elementTest)
    {
        if (elementTest is null)
        {
            throw new ArgumentNullException(nameof(elementTest));
        }
        return new WhitespacePolicy(PolicyXslt) { _stripperRules = new CustomRule(elementTest) };
    }

    private sealed class CustomRule(Predicate<QName> elementTest) : ISpaceStrippingRule
    {
        public int IsSpacePreserving(INodeName nodeName, ISchemaType? schemaType) =>
            elementTest(new QName(nodeName.StructuredQName)) ? Stripper.AlwaysStrip : Stripper.AlwaysPreserve;

        public ProxyReceiver? MakeStripper(IReceiver nextReceiver) => new Stripper(this, nextReceiver);
    }

    private WhitespacePolicy(int policy)
    {
        _policy = policy;
        _stripperRules = policy switch
        {
            PolicyAll => AllElementsSpaceStrippingRule.Instance,
            PolicyNone => NoElementsSpaceStrippingRule.Instance,
            PolicyIgnorable => IgnorableSpaceStrippingRule.Instance,
            _ => null,
        };
    }

    /// <summary>The policy of a compiled stylesheet package: its <c>xsl:strip-space</c> and <c>xsl:preserve-space</c>.</summary>
    /// <param name="pack">The package.</param>
    public WhitespacePolicy(XsltPackage pack)
        : this((pack ?? throw new ArgumentNullException(nameof(pack))).UnderlyingPreparedPackage)
    {
    }

    /// <summary>The policy of a stylesheet package: its <c>xsl:strip-space</c> and <c>xsl:preserve-space</c>.</summary>
    /// <param name="pack">The package.</param>
    internal WhitespacePolicy(StylesheetPackage pack)
    {
        _policy = PolicyXslt;
        _stripperRules = pack.StripperRules;
    }

    internal int Ordinal => _policy;

    /// <summary>
    /// The engine's rule for which whitespace text nodes to strip, or null for
    /// <see cref="Unspecified"/>.
    /// </summary>
    internal ISpaceStrippingRule? Implementation => _stripperRules;

    internal ISpaceStrippingRule? SpaceStrippingRule => _stripperRules;

    /// <summary>Makes a stripper in front of a receiver.</summary>
    internal IReceiver MakeStripper(IReceiver next) => new Stripper(_stripperRules!, next);
}
