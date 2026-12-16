// Ported from net/sf/saxon/functions/registry/XPath20FunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Functions.Registry;

/// <summary>The signatures, and implementations, of the functions of XPath 2.0.</summary>
internal sealed class XPath20FunctionSet : BuiltInFunctionSet
{
    /// <summary>The function set.</summary>
    public static XPath20FunctionSet Instance { get; } = new();

    private XPath20FunctionSet()
    {

        Register("abs", 1, e => e.Populate(() => new Abs(), NumericType.Instance, Opt, AsNumArg0)
                .Arg(0, NumericType.Instance, Opt, Empty));

        Register("adjust-date-to-timezone", 1, e => e.Populate(() => new Adjust_1(), BuiltInAtomicType.Date, Opt, Late | Card0)
                .Arg(0, BuiltInAtomicType.Date, Opt, Empty));

        Register("adjust-date-to-timezone", 2, e => e.Populate(() => new Adjust_2(), BuiltInAtomicType.Date, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Date, Opt, Empty)
                .Arg(1, BuiltInAtomicType.DayTimeDuration, Opt, null));

        Register("adjust-dateTime-to-timezone", 1, e => e.Populate(() => new Adjust_1(), BuiltInAtomicType.DateTime, Opt, Late | Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty));

        Register("adjust-dateTime-to-timezone", 2, e => e.Populate(() => new Adjust_2(), BuiltInAtomicType.DateTime, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty)
                .Arg(1, BuiltInAtomicType.DayTimeDuration, Opt, null));

        Register("adjust-time-to-timezone", 1, e => e.Populate(() => new Adjust_1(), BuiltInAtomicType.Time, Opt, Late | Card0)
                .Arg(0, BuiltInAtomicType.Time, Opt, Empty));

        Register("adjust-time-to-timezone", 2, e => e.Populate(() => new Adjust_2(), BuiltInAtomicType.Time, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Time, Opt, Empty)
                .Arg(1, BuiltInAtomicType.DayTimeDuration, Opt, null));

        Register("avg", 1, e => e.Populate(() => new Average(), BuiltInAtomicType.AnyAtomic, Opt, Uo)
                // can't say "same as first argument" because the avg of a set of integers is decimal
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty));

        Register("base-uri", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.AnyUri, Opt, CItem | Base | Late));

        Register("base-uri", 1, e => e.Populate(() => new BaseUri_1(), BuiltInAtomicType.AnyUri, Opt, Base)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, Empty));

        Register("boolean", 1, e => e.Populate(() => new BooleanFn(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, AnyItemType.Instance, Star | Ins, null));

        Register("ceiling", 1, e => e.Populate(() => new Ceiling(), NumericType.Instance, Opt, AsNumArg0)
                .Arg(0, NumericType.Instance, Opt, Empty));

        Register("codepoint-equal", 2, e => e.Populate(() => new CodepointEqual(), BuiltInAtomicType.Boolean, Opt, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty)
                .Arg(1, BuiltInAtomicType.String, Opt, Empty));

        Register("codepoints-to-string", 1, e => e.Populate(() => new CodepointsToString(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.Integer, Star, null));

        Register("collection", 0, e => e.Populate(() => new CollectionFn(), AnyItemType.Instance, Star, Base | Late));

        Register("collection", 1, e => e.Populate(() => new CollectionFn(), AnyItemType.Instance, Star, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("compare", 2, e => e.Populate(() => new Compare(), BuiltInAtomicType.Integer, Opt, DColl)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty)
                .Arg(1, BuiltInAtomicType.String, Opt, Empty));

        Register("compare", 3, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.Integer, Opt, Base)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty)
                .Arg(1, BuiltInAtomicType.String, Opt, Empty)
                .Arg(2, BuiltInAtomicType.String, One, null));

        RegisterVariadic("concat", 1, e => e.Populate(() => new Concat31(), BuiltInAtomicType.String, One, Seqv)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Opt, null));

        Register("contains", 2, e => e.Populate(() => new Contains(), BuiltInAtomicType.Boolean, One, DColl)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, BooleanValue.True));

        Register("contains", 3, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.Boolean, One, Base)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, BooleanValue.True)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("count", 1, e => e.Populate(() => new Count(), BuiltInAtomicType.Integer, One, Uo)
                .Arg(0, AnyItemType.Instance, Star | Ins, Int64Value.Zero));

        Register("current-date", 0, e => e.Populate(() => new DynamicContextAccessor.CurrentDate(), BuiltInAtomicType.Date, One, Late));

        Register("current-dateTime", 0, e => e.Populate(() => new DynamicContextAccessor.CurrentDateTime(), BuiltInAtomicType.DateTimeStamp, One, Late));

        Register("current-time", 0, e => e.Populate(() => new DynamicContextAccessor.CurrentTime(), BuiltInAtomicType.Time, One, Late));

        Register("data", 1, e => e.Populate(() => new Data_1(), BuiltInAtomicType.AnyAtomic, Star, 0)
                .Arg(0, AnyItemType.Instance, Star | Abs, Empty));

        Register("dateTime", 2, e => e.Populate(() => new DateTimeConstructor(), BuiltInAtomicType.DateTime, Opt, 0)
                .Arg(0, BuiltInAtomicType.Date, Opt, Empty)
                .Arg(1, BuiltInAtomicType.Time, Opt, Empty));

        Register("day-from-date", 1, e => e.Populate(() => new AccessorFn.DayFromDate(), BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Date, Opt, Empty));

        Register("day-from-dateTime", 1, e => e.Populate(() => new AccessorFn.DayFromDateTime(), BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty));

        Register("days-from-duration", 1, e => e.Populate(() => new AccessorFn.DaysFromDuration(), BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Duration, Opt, Empty));

        Register("deep-equal", 2, 4, e => e.Populate(() => new DeepEqual20(), BuiltInAtomicType.Boolean, One, Base)
                .Arg(0, AnyItemType.Instance, Star | Abs, null)
                .Arg(1, AnyItemType.Instance, Star | Abs, null)
                .Arg(2, BuiltInAtomicType.String, Opt | Abs, null)
                .Arg(3, Ma.Map.MapType.AnyMapType, Opt | Abs, null)); // 4th arg not allowed in 2.0/3.1, but we reject it at runtime

        Register("default-collation", 0, e => e.Populate(() => new StaticContextAccessor.DefaultCollation(), BuiltInAtomicType.String, One, DColl));

        Register("distinct-values", 1, e => e.Populate(() => new DistinctValues(), BuiltInAtomicType.AnyAtomic, Star, DColl | Uo)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty));

        Register("distinct-values", 2, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.AnyAtomic, Star, Base | Uo)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("doc", 1, e => e.Populate(() => new Doc(), NodeKindType.Document, Opt, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("doc-available", 1, e => e.Populate(() => new DocAvailable(), BuiltInAtomicType.Boolean, One, Base | Late)
                .Arg(0, BuiltInAtomicType.String, Opt, BooleanValue.False));

        Register("document-uri", 1, e => e.Populate(() => new DocumentUri_1(), BuiltInAtomicType.AnyUri, Opt, Late)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, Empty));

        Register("element-with-id", 1, e => e.Populate(() => new SuperId.ElementWithId(), NodeKindType.Element, Star, CDoc | Late | Uo)
                .Arg(0, BuiltInAtomicType.String, Star, Empty));

        Register("element-with-id", 2, e => e.Populate(() => new SuperId.ElementWithId(), NodeKindType.Element, Star, Uo)
                .Arg(0, BuiltInAtomicType.String, Star, Empty)
                .Arg(1, AnyXNodeType.Instance, One, null));

        Register("empty", 1, e => e.Populate(() => new Empty(), BuiltInAtomicType.Boolean, One, Uo)
                .Arg(0, AnyItemType.Instance, Star | Ins, BooleanValue.True));

        Register("encode-for-uri", 1, e => e.Populate(() => new EncodeForUri(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString));

        Register("ends-with", 2, e => e.Populate(() => new EndsWith(), BuiltInAtomicType.Boolean, One, DColl)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, BooleanValue.True));

        Register("ends-with", 3, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.Boolean, One, Base)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, BooleanValue.True)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("escape-html-uri", 1, e => e.Populate(() => new EscapeHtmlUri(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString));

        Register("error", 0, e => e.Populate(() => new Error(), ErrorType.Instance, Star, Late));

        Register("error", 1, e => e.Populate(() => new Error(), ErrorType.Instance, Star, Late)
                .Arg(0, BuiltInAtomicType.QName, Opt, null));

        Register("error", 2, e => e.Populate(() => new Error(), ErrorType.Instance, Star, Late)
                .Arg(0, BuiltInAtomicType.QName, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("error", 3, e => e.Populate(() => new Error(), AnyItemType.Instance, Star, Late)
                .Arg(0, BuiltInAtomicType.QName, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, AnyItemType.Instance, Star, null));

        Register("exactly-one", 1, e => e.Populate(() => new TreatFn.ExactlyOne(), AnyItemType.Instance, One, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Tra, null));

        Register("exists", 1, e => e.Populate(() => new Exists(), BuiltInAtomicType.Boolean, One, Uo)
                .Arg(0, AnyItemType.Instance, Star | Ins, BooleanValue.False));

        Register("false", 0, e => e.Populate(() => new ConstantSystemFunction.False(), BuiltInAtomicType.Boolean, One, 0));

        Register("floor", 1, e => e.Populate(() => new Floor(), NumericType.Instance, Opt, AsNumArg0)
                .Arg(0, NumericType.Instance, Opt, Empty));

        Register("hours-from-dateTime", 1, e => e.Populate(() => new AccessorFn.HoursFromDateTime(),
                                                           BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty));

        Register("hours-from-duration", 1, e => e.Populate(() => new AccessorFn.HoursFromDuration(),
                                                           BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Duration, Opt, Empty));

        Register("hours-from-time", 1, e => e.Populate(() => new AccessorFn.HoursFromTime(),
                                                       BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Time, Opt, Empty));

        Register("id", 1, e => e.Populate(() => new SuperId.Id(), NodeKindType.Element, Star, CDoc | Late | Uo)
                .Arg(0, BuiltInAtomicType.String, Star, Empty));

        Register("id", 2, e => e.Populate(() => new SuperId.Id(), NodeKindType.Element, Star, Late | Uo)
                .Arg(0, BuiltInAtomicType.String, Star, Empty)
                .Arg(1, AnyXNodeType.Instance, One | Nav, null));

        Register("idref", 1, e => e.Populate(() => new Idref(), AnyXNodeType.Instance, Star, CDoc | Late)
                .Arg(0, BuiltInAtomicType.String, Star, Empty));

        Register("idref", 2, e => e.Populate(() => new Idref(), AnyXNodeType.Instance, Star, Late)
                .Arg(0, BuiltInAtomicType.String, Star, Empty)
                .Arg(1, AnyXNodeType.Instance, One | Nav, null));

        Register("implicit-timezone", 0, e => e.Populate(() => new DynamicContextAccessor.ImplicitTimezone(), BuiltInAtomicType.DayTimeDuration, One, Late));

        Register("in-scope-prefixes", 1, e => e.Populate(() => new InScopePrefixes(), BuiltInAtomicType.String, Star, 0)
                .Arg(0, NodeKindType.Element, One | Ins, null));

        Register("index-of", 2, e => e.Populate(() => new IndexOf(), BuiltInAtomicType.Integer, Star, DColl)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty)
                .Arg(1, BuiltInAtomicType.AnyAtomic, One, null));

        Register("index-of", 3, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.Integer, Star, Base)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty)
                .Arg(1, BuiltInAtomicType.AnyAtomic, One, null)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("insert-before", 3, e => e.Populate(() => new InsertBefore(), AnyItemType.Instance, Star, 0)
                .Arg(0, AnyItemType.Instance, Star | Tra, null)
                .Arg(1, BuiltInAtomicType.Integer, One, null)
                .Arg(2, AnyItemType.Instance, Star | Tra, null));

        Register("iri-to-uri", 1, e => e.Populate(() => new IriToUri(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString));

        Register("lang", 1, 2, e => e.Populate(() => new Lang(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, AnyXNodeType.Instance, One | Ins, null, () => new ContextItemExpression()));

        Register("last", 0, e => e.Populate(() => new PositionAndLast.Last(), BuiltInAtomicType.Integer, One, Last | Late));

        Register("local-name", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.String, One, CItem | Late));

        Register("local-name", 1, e => e.Populate(() => new LocalName_1(), BuiltInAtomicType.String, One, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, StringValue.EmptyString)
        );

        Register("local-name-from-QName", 1, e => e.Populate(() => new AccessorFn.LocalNameFromQName(),
                                                             BuiltInAtomicType.NCName, Opt, 0)
                .Arg(0, BuiltInAtomicType.QName, Opt, Empty));

        Register("lower-case", 1, e => e.Populate(() => new LowerCase(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString));

        Register("matches", 2, e => e.Populate(() => new RegexFunctionSansFlags(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("matches", 3, e => e.Populate(() => new Matches(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("max", 1, e => e.Populate(() => new Minimax.Max(), BuiltInAtomicType.AnyAtomic, Opt, DColl | Uo | Card0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty));

        Register("max", 2, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.AnyAtomic, Opt, Base | Uo | Card0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("min", 1, e => e.Populate(() => new Minimax.Min(), BuiltInAtomicType.AnyAtomic, Opt, DColl | Uo | Card0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty));

        Register("min", 2, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.AnyAtomic, Opt, Base | Uo | Card0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, Empty)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("minutes-from-dateTime", 1, e => e.Populate(() => new AccessorFn.MinutesFromDateTime(),
                                                             BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty));

        Register("minutes-from-duration", 1, e => e.Populate(() => new AccessorFn.MinutesFromDuration(),
                                                             BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Duration, Opt, Empty));

        Register("minutes-from-time", 1, e => e.Populate(() => new AccessorFn.MinutesFromTime(),
                                                         BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Time, Opt, Empty));

        Register("month-from-date", 1, e => e.Populate(() => new AccessorFn.MonthFromDate(),
                                                       BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Date, Opt, Empty));

        Register("month-from-dateTime", 1, e => e.Populate(() => new AccessorFn.MonthFromDateTime(),
                                                           BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty));

        Register("months-from-duration", 1, e => e.Populate(() => new AccessorFn.MonthsFromDuration(),
                                                            BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Duration, Opt, Empty));

        Register("name", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.String, One, CItem | Late));

        Register("name", 1, e => e.Populate(() => new Name_1(), BuiltInAtomicType.String, One, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, StringValue.EmptyString));

        Register("namespace-uri", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.AnyUri, One, CItem | Late));

        Register("namespace-uri", 1, e => e.Populate(() => new NamespaceUriFn_1(), BuiltInAtomicType.AnyUri, One, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, StringValue.EmptyString));

        Register("namespace-uri-for-prefix", 2, e => e.Populate(() => new NamespaceForPrefix(), BuiltInAtomicType.AnyUri, Opt, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, NodeKindType.Element, One | Ins, null));

        Register("namespace-uri-from-QName", 1, e => e.Populate(() => new AccessorFn.NamespaceUriFromQName(), BuiltInAtomicType.AnyUri, Opt, Card0)
                .Arg(0, BuiltInAtomicType.QName, Opt, Empty));

        Register("nilled", 1, e => e.Populate(() => new Nilled_1(), BuiltInAtomicType.Boolean, Opt, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, Empty));

        Register("node-name", 1, e => e.Populate(() => new NodeName_1(), BuiltInAtomicType.QName, Opt, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, Empty));

        Register("not", 1, e => e.Populate(() => new NotFn(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, AnyItemType.Instance, Star | Ins, BooleanValue.True));

        Register("normalize-space", 0, e => e.Populate(() => new ContextItemAccessorFunction.StringAccessor(), BuiltInAtomicType.String, One, CItem | Late));

        Register("normalize-space", 1, e => e.Populate(() => new NormalizeSpace_1(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("normalize-unicode", 1, e => e.Populate(() => new NormalizeUnicode(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString));

        Register("normalize-unicode", 2, e => e.Populate(() => new NormalizeUnicode(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("number", 0, e => e.Populate(() => new ContextItemAccessorFunction.Number_0(), BuiltInAtomicType.Double, One, CItem | Late));

        Register("number", 1, e => e.Populate(() => new Number_1(), BuiltInAtomicType.Double, One, 0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Opt, DoubleValue.NaN));

        Register("one-or-more", 1, e => e.Populate(() => new TreatFn.OneOrMore(), AnyItemType.Instance, Plus, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Tra, null));

        Register("position", 0, e => e.Populate(() => new PositionAndLast.Position(), BuiltInAtomicType.Integer, One, Posn | Late));

        Register("prefix-from-QName", 1, e => e.Populate(() => new AccessorFn.PrefixFromQName(), BuiltInAtomicType.NCName, Opt, 0)
                .Arg(0, BuiltInAtomicType.QName, Opt, Empty));

        Register("QName", 2, e => e.Populate(() => new QNameFn(), BuiltInAtomicType.QName, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("remove", 2, e => e.Populate(() => new Remove(), AnyItemType.Instance, Star, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Tra, Empty)
                .Arg(1, BuiltInAtomicType.Integer, One, null));

        Register("replace", 3, e => e.Populate(() => new RegexFunctionSansFlags(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("replace", 4, e => e.Populate(Replace.Make20, BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, One, null)
                .Arg(3, BuiltInAtomicType.String, One, null));

        Register("resolve-QName", 2, e => e.Populate(() => new ResolveQName(), BuiltInAtomicType.QName, Opt, Card0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty)
                .Arg(1, NodeKindType.Element, One | Ins, null));

        Register("resolve-uri", 1, e => e.Populate(() => new ResolveUri(), BuiltInAtomicType.AnyUri, Opt, Card0 | Base)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("resolve-uri", 2, e => e.Populate(() => new ResolveUri(), BuiltInAtomicType.AnyUri, Opt, Card0)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("reverse", 1, e => e.Populate(() => new Reverse(), AnyItemType.Instance, Star, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Nav, Empty));

        Register("root", 0, e => e.Populate(() => new ContextItemAccessorFunction(), AnyGNodeType.Instance, One, CItem | Late));

        Register("root", 1, e => e.Populate(() => new Root_1(), AnyGNodeType.Instance, Opt, Card0)
                .Arg(0, AnyGNodeType.Instance, Opt | Nav, Empty));

        Register("round", 1, e => e.Populate(() => new Round(), NumericType.Instance, Opt, AsNumArg0)
                .Arg(0, NumericType.Instance, Opt, Empty));

        Register("round-half-to-even", 1, e => e.Populate(() => new RoundHalfToEven(), NumericType.Instance, Opt, AsNumArg0)
                .Arg(0, NumericType.Instance, Opt, Empty));

        Register("round-half-to-even", 2, e => e.Populate(() => new RoundHalfToEven(), NumericType.Instance, Opt, AsNumArg0)
                .Arg(0, NumericType.Instance, Opt, Empty)
                .Arg(1, BuiltInAtomicType.Integer, One, null));

        Register("seconds-from-dateTime", 1, e => e.Populate(() => new AccessorFn.SecondsFromDateTime(), BuiltInAtomicType.Decimal, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty));

        Register("seconds-from-duration", 1, e => e.Populate(() => new AccessorFn.SecondsFromDuration(), BuiltInAtomicType.Decimal, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Duration, Opt, Empty));

        Register("seconds-from-time", 1, e => e.Populate(() => new AccessorFn.SecondsFromTime(), BuiltInAtomicType.Decimal, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Time, Opt, Empty));

        Register("starts-with", 2, e => e.Populate(() => new StartsWith(), BuiltInAtomicType.Boolean, One, DColl)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, BooleanValue.True));

        Register("starts-with", 3, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.Boolean, One, Base)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, BooleanValue.True)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("static-base-uri", 0, e => e.Populate(() => new StaticBaseUri(), BuiltInAtomicType.AnyUri, Opt, Base | Late));

        Register("string", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.String, One, CItem | Late));

        Register("string", 1, e => e.Populate(() => new String_1(), BuiltInAtomicType.String, One, 0)
                .Arg(0, AnyItemType.Instance, Opt | Abs, StringValue.EmptyString));

        Register("string-length", 0, e => e.Populate(() => new ContextItemAccessorFunction.StringAccessor(), BuiltInAtomicType.Integer, One, CItem | Late));

        Register("string-length", 1, e => e.Populate(() => new StringLength_1(), BuiltInAtomicType.Integer, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("string-join", 2, e => e.Populate(() => new StringJoin(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, StringValue.EmptyString)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("string-to-codepoints", 1, e => e.Populate(() => new StringToCodepoints(), BuiltInAtomicType.Integer, Star, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("subsequence", 2, e => e.Populate(() => new Subsequence_2(), AnyItemType.Instance, Star, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Tra, Empty)
                .Arg(1, NumericType.Instance, One, null));

        Register("subsequence", 3, e => e.Populate(() => new Subsequence_3(), AnyItemType.Instance, Star, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Tra, Empty)
                .Arg(1, NumericType.Instance, One, null)
                .Arg(2, NumericType.Instance, One, null));

        Register("substring", 2, e => e.Populate(() => new Substring(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString)
                .Arg(1, NumericType.Instance, One, null));

        Register("substring", 3, e => e.Populate(() => new Substring(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString)
                .Arg(1, NumericType.Instance, One, null)
                .Arg(2, NumericType.Instance, Opt, null));

        Register("substring-after", 2, e => e.Populate(() => new SubstringAfter(), BuiltInAtomicType.String, One, DColl)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, null));

        Register("substring-after", 3, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.String, One, Base)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, null)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("substring-before", 2, e => e.Populate(() => new SubstringBefore(), BuiltInAtomicType.String, One, DColl)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, StringValue.EmptyString));

        Register("substring-before", 3, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.String, One, Base)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, BuiltInAtomicType.String, Opt, StringValue.EmptyString)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("sum", 1, e => e.Populate(() => new Sum(), BuiltInAtomicType.AnyAtomic, One, Uo)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, null));

        Register("sum", 1, 2, e => e.Populate(() => new Sum(), BuiltInAtomicType.AnyAtomic, Opt, Uo)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, null)
                .Arg(1, BuiltInAtomicType.AnyAtomic, Opt, null));

        Register("timezone-from-date", 1, e => e.Populate(() => new AccessorFn.TimezoneFromDate(), BuiltInAtomicType.DayTimeDuration, Opt, 0)
                .Arg(0, BuiltInAtomicType.Date, Opt, Empty));

        Register("timezone-from-dateTime", 1, e => e.Populate(() => new AccessorFn.TimezoneFromDateTime(),
                                                              BuiltInAtomicType.DayTimeDuration, Opt, 0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty));

        Register("timezone-from-time", 1, e => e.Populate(() => new AccessorFn.TimezoneFromTime(),
                                                          BuiltInAtomicType.DayTimeDuration, Opt, 0)
                .Arg(0, BuiltInAtomicType.Time, Opt, Empty));

        Register("tokenize", 2, e => e.Populate(() => new RegexFunctionSansFlags(), BuiltInAtomicType.String, Star, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("tokenize", 3, e => e.Populate(() => new Tokenize_3(), BuiltInAtomicType.String, Star, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("trace", 2, e => e.Populate(() => new Trace(), AnyItemType.Instance, Star, AsArg0 | Late)
                .Arg(0, AnyItemType.Instance, Star | Tra, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("translate", 3, e => e.Populate(() => new Translate(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, One, null));

        Register("true", 0, e => e.Populate(() => new ConstantSystemFunction.True(), BuiltInAtomicType.Boolean, One, 0));

        Register("unordered", 1, e => e.Populate(() => new Unordered(), AnyItemType.Instance, Star, AsArg0 | Filter | Uo)
                .Arg(0, AnyItemType.Instance, Star | Tra, Empty));

        Register("upper-case", 1, e => e.Populate(() => new UpperCase(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, StringValue.EmptyString));

        Register("year-from-date", 1, e => e.Populate(() => new AccessorFn.YearFromDate(),
                                                      BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Date, Opt, Empty));

        Register("year-from-dateTime", 1, e => e.Populate(() => new AccessorFn.YearFromDateTime(),
                                                          BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.DateTime, Opt, Empty));

        Register("years-from-duration", 1, e => e.Populate(() => new AccessorFn.YearsFromDuration(),
                                                           BuiltInAtomicType.Integer, Opt, Card0)
                .Arg(0, BuiltInAtomicType.Duration, Opt, Empty));

        Register("zero-or-one", 1, e => e.Populate(() => new TreatFn.ZeroOrOne(), AnyItemType.Instance, Opt, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Tra, null));
    }
}
