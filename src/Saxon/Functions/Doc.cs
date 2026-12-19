// Ported from net/sf/saxon/functions/Doc.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:doc()</c>: the document at a URI.</summary>
/// <remarks>
/// XPath 4.0's options map comes with XPath 4.0. Java's pre-evaluation of <c>doc()</c> with
/// a literal URI at compile time (<c>Feature.PRE_EVALUATE_DOC_FUNCTION</c>, off by default)
/// isn't ported: the document is always read when the call is evaluated.
/// </remarks>
internal class Doc : SystemFunction
{
    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        return args[0].Cardinality & ~StaticProperty.AllowsMany;
    }

    /// <summary>
    /// The special properties of a call: the result is at most one document node, which already
    /// exists, so it's in document order with no duplicates.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    public override int GetSpecialProperties(Expression[] arguments) =>
        StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset |
        StaticProperty.NoNodesNewlyCreated | StaticProperty.SingleDocumentNodeset;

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
        if (arguments[0].Head() is not AtomicValue hrefVal)
        {
            return EmptySequence.Instance;
        }
        var href = hrefVal.StringValue;
        // In XSLT, doc() strips whitespace by the rules of the package it is called from
        var packageData = RetainedStaticContext.PackageData;
        var rule = packageData is Style.StylesheetPackage pack
            ? pack.SpaceStrippingRule ?? NoElementsSpaceStrippingRule.Instance
            : null;
        var item = DocumentFn.MakeDoc(href, RetainedStaticContext.StaticBaseUriString, true, context, false, rule, packageData);
        if (item is null)
        {
            // we failed to read the document
            throw new XPathException("Failed to load document " + href, "FODC0002", context);
        }
        if (context.Controller is Trans.XsltController xc)
        {
            // the parse options' applicable accumulators: null, meaning all of them
            xc.AccumulatorManager.SetApplicableAccumulators(item.TreeInfo, null);
        }
        return item;
    }
}
