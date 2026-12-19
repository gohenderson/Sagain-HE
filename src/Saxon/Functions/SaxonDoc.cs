// Ported from net/sf/saxon/functions/SaxonDoc.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Accum;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Style;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// <c>saxon:doc(href, options)</c>: reads a document, as <c>doc()</c> does, with parsing
/// options. Unlike <c>doc()</c>, it reads the document again each time, and doesn't put it in
/// the document pool. (Java <c>SaxonDoc</c>.)
/// </summary>
/// <remarks>
/// As in Saxon-HE, the options <c>validation</c> and <c>type</c> make no difference (there is
/// no schema), nor do <c>base-uri</c>, <c>stable</c> and <c>use-xsi-schema-location</c>,
/// which the Java accepts but doesn't read. The port's parser can't validate against a DTD, so
/// <c>dtd-validation</c> = true fails with SXXP0003 (ARCHITECTURE.md, "Differences").
/// </remarks>
internal class SaxonDoc : SystemFunction, ICallable
{
    /// <summary>Makes the options parameter.</summary>
    /// <param name="version">The XPath version, such as 31.</param>
    /// <returns>The options the function accepts, with their types.</returns>
    public static OptionsParameter MakeOptionsParameter(int version)
    {
        var listOfQNames = BuiltInAtomicType.QName.ZeroOrMore();
        var op = new OptionsParameter(version);
        op.AddAllowedOption("base-uri", SequenceType.SingleString);
        op.AddAllowedOption("validation", SequenceType.SingleString);
        op.SetAllowedValues("validation", "SXZZ0001", "strict", "lax", "preserve", "strip", "skip");
        op.AddAllowedOption("type", BuiltInAtomicType.QName.One());
        op.AddAllowedOption("strip-space", SequenceType.SingleString);
        op.SetAllowedValues("strip-space", "SXZZ0001", "none", "all", "ignorable", "package-defined", "default");
        op.AddAllowedOption("stable", SequenceType.SingleBoolean);
        op.AddAllowedOption("dtd-validation", SequenceType.SingleBoolean);
        op.AddAllowedOption("accumulators", listOfQNames);
        op.AddAllowedOption("use-xsi-schema-location", SequenceType.SingleBoolean);
        return op;
    }

    // The parse options the Java's setParseOptions makes, as far as the port's parser has them.
    private sealed class DocOptions
    {
        public ISpaceStrippingRule? SpaceStrippingRule;
        public ISet<Accumulator>? ApplicableAccumulators;
    }

    private static DocOptions SetParseOptions(RetainedStaticContext rsc, Dictionary<string, IGroundedValue> checkedOptions)
    {
        var result = new DocOptions();
        if (checkedOptions.TryGetValue("validation", out var value))
        {
            var valStr = value.Head()!.StringValue;
            if (valStr == "skip")
            {
                valStr = "strip";
            }
            var v = Validation.GetCode(valStr);
            if (v == Validation.Invalid)
            {
                throw new XPathException("Invalid validation value " + valStr, "SXZZ0002");
            }
            // Saxon-HE has no schema: the Java's schema validation mode makes no difference.
        }
        // "type": validation by a schema type, which makes no difference in Saxon-HE either.
        if (checkedOptions.TryGetValue("strip-space", out value))
        {
            switch (value.Head()!.StringValue)
            {
                case "all":
                    result.SpaceStrippingRule = AllElementsSpaceStrippingRule.Instance;
                    break;
                case "none":
                    result.SpaceStrippingRule = NoElementsSpaceStrippingRule.Instance;
                    break;
                case "ignorable":
                    result.SpaceStrippingRule = IgnorableSpaceStrippingRule.Instance;
                    break;
                case "package-defined":
                case "default":
                    if (rsc.PackageData is StylesheetPackage sp)
                    {
                        result.SpaceStrippingRule = sp.SpaceStrippingRule;
                    }
                    break;
            }
        }
        if (checkedOptions.TryGetValue("dtd-validation", out value) && ((BooleanValue)value.Head()!).BoolValue)
        {
            throw new XPathException("DTD validation isn't supported by this port's XML parser", "SXXP0003");
        }
        if (checkedOptions.TryGetValue("accumulators", out value))
        {
            var reg = rsc.PackageData.AccumulatorRegistry;
            var accumulators = new HashSet<Accumulator>();
            using var iter = value.Iterate();
            while (iter.Next() is QNameValue name)
            {
                // As in the Java, an unknown name is ignored.
                if (reg?.GetAccumulator(name.StructuredQName) is { } acc)
                {
                    accumulators.Add(acc);
                }
            }
            result.ApplicableAccumulators = accumulators;
        }
        return result;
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
        if (arguments[0].Head() is not AtomicValue hrefVal)
        {
            return EmptySequence.Instance;
        }
        var href = hrefVal.StringValue;
        var param = (MapItem)arguments[1].Head()!;
        var checkedOptions = Details.OptionDetails!.ProcessSuppliedOptions(param, context, 40);
        var parseOptions = SetParseOptions(RetainedStaticContext, checkedOptions);
        var item = Fetch(href, parseOptions, context).RootNode
            ?? throw new XPathException("Failed to load document " + href, "FODC0002", context);
        if (context.Controller is XsltController xc)
        {
            xc.AccumulatorManager.SetApplicableAccumulators(item.TreeInfo, parseOptions.ApplicableAccumulators);
        }
        return item;
    }

    private ITreeInfo Fetch(string href, DocOptions options, IXPathContext context)
    {
        var config = context.Configuration;
        JavaUri abs;
        try
        {
            abs = ResolveUri.MakeAbsolute(href, StaticBaseUriString);
        }
        catch (FormatException e)
        {
            throw new XPathException("Invalid URI supplied to saxon:doc - " + e.Message, "FODC0002");
        }
        // The Java's source resolver returns the StreamSource as it is.
        Source source = new StreamSource { SystemId = abs.ToAsciiString() };
        var rule = options.SpaceStrippingRule;
        var model = context.Controller?.Model ?? config.ParseOptions.Model;
        return DocumentFn.Parse(source, config, rule is NoElementsSpaceStrippingRule ? null : rule, model, "SXXP0003");
    }

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset |
        StaticProperty.NoNodesNewlyCreated | StaticProperty.SingleDocumentNodeset;
}
