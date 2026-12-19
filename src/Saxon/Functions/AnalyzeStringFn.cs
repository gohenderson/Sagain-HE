// Ported from net/sf/saxon/functions/AnalyzeStringFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Tree.Tiny;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>The function <c>fn:analyze-string()</c>.</summary>
/// <remarks>
/// The Java writes the result through a <c>ComplexContentOutputter</c> to the controller's
/// builder; the port gives the controller's builder the same events directly, with each
/// element's attributes and its one namespace (the default namespace, <c>fn:</c>'s) as the
/// outputter would pass them on.
/// </remarks>
internal class AnalyzeStringFn : RegexFunction
{
    private static readonly FingerprintedQName ResultName = new("", NamespaceUri.Fn, "analyze-string-result");
    private static readonly FingerprintedQName NonMatchName = new("", NamespaceUri.Fn, "non-match");
    private static readonly FingerprintedQName MatchName = new("", NamespaceUri.Fn, "match");
    private static readonly FingerprintedQName GroupName = new("", NamespaceUri.Fn, "group");
    private static readonly FingerprintedQName LookaheadGroupName = new("", NamespaceUri.Fn, "lookahead-group");
    private static readonly NoNamespaceName GroupNrName = new("nr");
    private static readonly NoNamespaceName PositionName = new("position");
    private static readonly NoNamespaceName ValueName = new("value");
    private static readonly NamespaceMap Namespaces = NamespaceMap.Of("", NamespaceUri.Fn);

    /// <inheritdoc/>
    protected override bool AllowRegexMatchingEmptyString() =>
        RetainedStaticContext.PackageData.HostLanguageVersion >= 40;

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
        var inputItem = arguments[0].Head();
        var input = inputItem is null ? EmptyUnicodeString.Instance : inputItem.UnicodeStringValue;
        var re = GetRegularExpression(arguments, 1, 2)!;
        var iter = re.Analyze(input);
        var controller = context.Controller ?? throw new Trans.NoDynamicContextException("No controller available");
        var builder = controller.MakeBuilder();
        if (builder is TinyBuilder tiny)
        {
            tiny.Statistics = controller.Configuration.TreeStatistics.SourceDocumentStatistics;
        }
        builder.BaseUri = StaticBaseUriString;
        builder.Durability = Durability.Temporary;
        var handler = new LocalRegexMatchHandler(builder);
        builder.Open();
        StartElement(builder, ResultName, EmptyAttributeMap.Instance);
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            if (iter.IsMatching)
            {
                StartElement(builder, MatchName, EmptyAttributeMap.Instance);
                iter.ProcessMatchingSubstring(handler);
                builder.EndElement();
            }
            else
            {
                StartElement(builder, NonMatchName, EmptyAttributeMap.Instance);
                builder.Characters(item.UnicodeStringValue, Loc.None, ReceiverOption.None);
                builder.EndElement();
            }
        }
        builder.EndElement();
        builder.Close();
        return builder.CurrentRoot!;
    }

    private static void StartElement(Builder builder, INodeName name, IAttributeMap attributes) =>
        builder.StartElement(name, Untyped.Instance, attributes, Namespaces, Loc.None, ReceiverOption.None);

    private static AttributeInfo Attribute(NoNamespaceName name, int value) =>
        new(name, BuiltInAtomicType.UntypedAtomic, value.ToString(CultureInfo.InvariantCulture), Loc.None, ReceiverOption.None);

    private sealed class LocalRegexMatchHandler(Builder builder) : IRegexMatchHandler
    {
        public void Characters(UnicodeString s) => builder.Characters(s, Loc.None, ReceiverOption.None);

        public void OnGroupStart(int groupNumber) =>
            StartElement(builder, GroupName, SingletonAttributeMap.Of(Attribute(GroupNrName, groupNumber)));

        public void OnGroupEnd(int groupNumber) => builder.EndElement();

        public void OnLookaheadGroup(int groupNumber, int position, UnicodeString value)
        {
            var attributes = new SmallAttributeMap(
            [
                Attribute(GroupNrName, groupNumber),
                Attribute(PositionName, position),
                new AttributeInfo(ValueName, BuiltInAtomicType.UntypedAtomic, value.ToString(), Loc.None, ReceiverOption.None),
            ]);
            StartElement(builder, LookaheadGroupName, attributes);
            builder.EndElement();
        }
    }
}
