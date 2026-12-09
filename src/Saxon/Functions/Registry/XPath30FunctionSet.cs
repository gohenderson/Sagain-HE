// Ported from net/sf/saxon/functions/registry/XPath30FunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Functions.Hof;
using Saxon.Om;
using Saxon.Pattern;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Functions.Registry;

/// <summary>The signatures, and implementations, of the functions XPath 3.0 adds to XPath 2.0's.</summary>
/// <remarks>
/// The functions that need what isn't ported yet (formatting, parsing and serializing XML,
/// resources, collections, the document pool, environment variables, and <c>path()</c>'s
/// XPath 4.0 options) are
/// registered as <see cref="BuiltInFunctionSet.NotPorted"/>.
/// </remarks>
public sealed class XPath30FunctionSet : BuiltInFunctionSet
{
    /// <summary>The function set.</summary>
    public static XPath30FunctionSet Instance { get; } = new();

    private XPath30FunctionSet()
    {
        ImportFunctionSet(XPath20FunctionSet.Instance);

        Register("analyze-string", 2, e => e.Populate(() => new RegexFunctionSansFlags(), NodeKindType.Element, One, Late | New)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        IItemType analyzeStringReturnType =
            new PortableNamedXNodeType(SaxonType.Element, new StructuredQName("", NamespaceUri.Fn, "analyze-string-result"));

        Register("analyze-string", 3, e => e.Populate(() => new AnalyzeStringFn(), analyzeStringReturnType, One, Late | New)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, Opt, null));

        Register("apply", 2, e => e.Populate(() => new ApplyFn(), AnyItemType.Instance, Star, Late)
            .Arg(0, AnyFunctionType.Instance, One, null)
            .Arg(1, Ma.Arrays.ArrayItemType.AnyArrayType, One, null));

        Register("available-environment-variables", 0, e => e.Populate(() => new AvailableEnvironmentVariables(), BuiltInAtomicType.String, Star, Late));

        Register("data", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.AnyAtomic, Star, CItem | Late));

        Register("document-uri", 0, e => e.Populate(() => new ContextItemAccessorFunction(),
                 BuiltInAtomicType.AnyUri, Opt, CItem | Late));

        Register("element-with-id", 1, e => e.Populate(() => new SuperId.ElementWithId(), NodeKindType.Element, Star, CItem | Late | Uo)
                .Arg(0, BuiltInAtomicType.String, Star, Empty));

        Register("element-with-id", 2, e => e.Populate(() => new SuperId.ElementWithId(), NodeKindType.Element, Star, Uo)
                .Arg(0, BuiltInAtomicType.String, Star, Empty)
                .Arg(1, AnyXNodeType.Instance, One, null));

        Register("environment-variable", 1, e => e.Populate(() => new EnvironmentVariable(), BuiltInAtomicType.String, Opt, Late)
                .Arg(0, BuiltInAtomicType.String, One, null));

        var predicate = new SpecificFunctionType([SequenceType.SingleItem], SequenceType.SingleBoolean);

        Register("filter", 2, e => e.Populate(() => new FilterFn(), AnyItemType.Instance, Star, AsArg0 | Late)
                .Arg(0, AnyItemType.Instance, Star | Tra, Empty)
                .Arg(1, predicate, One, null));

        var foldLeftArg = new SpecificFunctionType([SequenceType.AnySequence, SequenceType.SingleItem], SequenceType.AnySequence);

        Register("fold-left", 3, e => e.Populate(() => new FoldLeftFn(), AnyItemType.Instance, Star, Late)
                .Arg(0, AnyItemType.Instance, Star, null)
                .Arg(1, AnyItemType.Instance, Star, null)
                .Arg(2, foldLeftArg, One, null));

        var foldRightArg = new SpecificFunctionType([SequenceType.SingleItem, SequenceType.AnySequence], SequenceType.AnySequence);

        Register("fold-right", 3, e => e.Populate(() => new FoldRightFn(), AnyItemType.Instance, Star, Late)
                .Arg(0, AnyItemType.Instance, Star, null)
                .Arg(1, AnyItemType.Instance, Star, null)
                .Arg(2, foldRightArg, One, null));

        var forEachArg = new SpecificFunctionType([SequenceType.SingleItem], SequenceType.AnySequence);

        Register("for-each", 2, e => e.Populate(() => new ForEachFn(), AnyItemType.Instance, Star, Late)
                .Arg(0, AnyItemType.Instance, Star, Empty)
                .Arg(1, forEachArg, One, null));

        var forEachPairArg = new SpecificFunctionType([SequenceType.SingleItem, SequenceType.SingleItem], SequenceType.AnySequence);

        Register("for-each-pair", 3, e => e.Populate(() => new ForEachPairFn(), AnyItemType.Instance, Star, Late)
                .Arg(0, AnyItemType.Instance, Star, Empty)
                .Arg(1, AnyItemType.Instance, Star, Empty)
                .Arg(2, forEachPairArg, One, null));

        Register("format-date", 2, e => e.Populate(() => new FormatDate(), BuiltInAtomicType.String, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Date, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("format-date", 5, e => e.Populate(() => new FormatDate(), BuiltInAtomicType.String, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Date, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, Opt, null)
                .Arg(3, BuiltInAtomicType.String, Opt, null)
                .Arg(4, BuiltInAtomicType.String, Opt, null));

        Register("format-dateTime", 2, e => e.Populate(() => new FormatDate(), BuiltInAtomicType.String, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("format-dateTime", 5, e => e.Populate(() => new FormatDate(), BuiltInAtomicType.String, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, Opt, null)
                .Arg(3, BuiltInAtomicType.String, Opt, null)
                .Arg(4, BuiltInAtomicType.String, Opt, null));

        Register("format-integer", 2, e => e.Populate(() => new FormatInteger(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.Integer, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("format-integer", 3, e => e.Populate(() => new FormatInteger(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.Integer, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, Opt, null));

        Register("format-number", 2, e => e.Populate(() => new FormatNumber(), BuiltInAtomicType.String, One, Late)
                .Arg(0, NumericType.Instance, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("format-number", 3, e => e.Populate(() => new FormatNumber(), BuiltInAtomicType.String, One, Ns | Late)
                .Arg(0, NumericType.Instance, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, Opt, null));

        Register("format-time", 2, e => e.Populate(() => new FormatDate(), BuiltInAtomicType.String, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Time, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("format-time", 5, e => e.Populate(() => new FormatDate(), BuiltInAtomicType.String, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Time, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, Opt, null)
                .Arg(3, BuiltInAtomicType.String, Opt, null)
                .Arg(4, BuiltInAtomicType.String, Opt, null));

        Register("function-arity", 1, e => e.Populate(() => new FunctionArity(), BuiltInAtomicType.Integer, One, 0)
                .Arg(0, AnyFunctionType.Instance, One, null));

        Register("function-lookup", 2, e => e.Populate(() => new FunctionLookup(), AnyFunctionType.Instance, Opt, Focus | DependsOnStaticContext | Late)
                .Arg(0, BuiltInAtomicType.QName, One, null)
                .Arg(1, BuiltInAtomicType.Integer, One, null));

        Register("function-name", 1, e => e.Populate(() => new FunctionName(), BuiltInAtomicType.QName, Opt, 0)
                .Arg(0, AnyFunctionType.Instance, One, null));

        Register("generate-id", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.String, One, CItem | Late));

        Register("generate-id", 1, e => e.Populate(() => new GenerateId_1(), BuiltInAtomicType.String, One, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, StringValue.EmptyString));

        Register("has-children", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.Boolean,
                 One, CItem | Late));

        Register("has-children", 1, e => e.Populate(() => new HasChildren_1(), BuiltInAtomicType.Boolean,
                 One, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, null));

        Register("head", 1, e =>
        {
            return e.Populate(() => new HeadFn(), AnyItemType.Instance,
                              Opt, Filter)
                    .Arg(0, AnyItemType.Instance, Star | Tra, null);
        });

        Register("innermost", 1, e => e.Populate(() => new Innermost(), AnyXNodeType.Instance,
                                                 Star, 0)
                .Arg(0, AnyXNodeType.Instance, Star | Nav, null));

        Register("nilled", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.Boolean, Opt, CItem | Late));

        Register("node-name", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.QName, Opt, CItem | Late));

        Register("outermost", 1, e => e.Populate(() => new Outermost(), AnyXNodeType.Instance, Star, AsArg0 | Filter)
                .Arg(0, AnyXNodeType.Instance, Star | Tra, null));

        Register("parse-xml", 1, e => e.Populate(() => new ParseXml(), new DocumentNodeType(NodeKindType.Element), Opt, Late | New)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("parse-xml-fragment", 1, e => e.Populate(() => new ParseXmlFragment(), NodeKindType.Document, Opt, Late | New)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("path", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.String, Opt, CItem | Late));

        Register("path", 1, e => e.Populate(() => new PathFn(), BuiltInAtomicType.String, Opt, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Nav, null));

        Register("round", 2, e => e.Populate(() => new Round(), NumericType.Instance, Opt, AsNumArg0)
                .Arg(0, NumericType.Instance, Opt, Empty)
                .Arg(1, BuiltInAtomicType.Integer, One, null));

        Register("serialize", 1, e => e.Populate(() => new Serialize(), BuiltInAtomicType.String, One, 0)
                .Arg(0, AnyItemType.Instance, Star, null));

        Register("sort", 1, e => e.Populate(() => new Hof.Sort(), AnyItemType.Instance, Star, 0)
                .Arg(0, AnyItemType.Instance, Star, null));

        Register("string-join", 1, e => e.Populate(() => new StringJoin(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, StringValue.EmptyString));

        Register("tail", 1, e => e.Populate(() => new TailFn(), AnyItemType.Instance, Star, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Tra, null));

        Register("unparsed-text", 1, e => e.Populate(() => new UnparsedText(), BuiltInAtomicType.String, Opt, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("unparsed-text", 2, e => e.Populate(() => new UnparsedText(), BuiltInAtomicType.String, Opt, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("unparsed-text-available", 1, e => e.Populate(() => new UnparsedTextAvailable(), BuiltInAtomicType.Boolean, One, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, BooleanValue.False));

        Register("unparsed-text-available", 2, e => e.Populate(() => new UnparsedTextAvailable(), BuiltInAtomicType.Boolean, One, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, BooleanValue.False)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("unparsed-text-lines", 1, e => e.Populate(() => new UnparsedTextLines(), BuiltInAtomicType.String, Star, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("unparsed-text-lines", 2, e => e.Populate(() => new UnparsedTextLines(), BuiltInAtomicType.String, Star, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("uri-collection", 0, NotPorted("collections"));

        Register("uri-collection", 1, NotPorted("collections"));
    }
}
