// Ported from net/sf/saxon/ma/map/MapFunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>The functions in the <c>map:</c> namespace.</summary>
/// <remarks>
/// <c>map:find</c>, which returns an array, comes with arrays. XPath 4.0's functions
/// (<c>map:filter</c>, <c>map:build</c>, <c>map:entries</c> and so on) and record types aren't
/// ported: 4.0 needs Saxon-PE. Streaming
/// (<c>getStreamerName</c>) isn't ported.
/// </remarks>
internal sealed class MapFunctionSet : BuiltInFunctionSet
{
    private static readonly MapFunctionSet TheInstance31 = new(31);
    private static readonly MapFunctionSet TheInstance40 = new(40);

    private MapFunctionSet(int version) => Init(version);

    /// <summary>The function set for an XPath version.</summary>
    /// <param name="version">The version, such as 31.</param>
    public static MapFunctionSet GetInstance(int version) => version >= 40 ? TheInstance40 : TheInstance31;

    /// <summary>What to do when two maps being merged have the same key.</summary>
    /// <param name="existing">The value already in the map.</param>
    /// <param name="newValue">The new value.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The value to keep.</returns>
    /// <exception cref="XPathException">Duplicates are an error.</exception>
    public delegate IGroundedValue OnDuplicatesAction(IGroundedValue existing, IGroundedValue newValue, IXPathContext? context);

    /// <summary>The action for the <c>duplicates</c> option.</summary>
    /// <param name="options">The options' values.</param>
    /// <param name="defaultAction">The action when the option is absent.</param>
    /// <param name="duplicatesErrorCode">The error code for <c>reject</c>.</param>
    public static OnDuplicatesAction GetDuplicatesCombiner(Dictionary<string, IGroundedValue> options, string defaultAction,
        string duplicatesErrorCode)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        IGroundedValue duplicatesOption;
        if (!options.TryGetValue("duplicates", out var option))
        {
            duplicatesOption = new StringValue(defaultAction);
        }
        else
        {
            duplicatesOption = (IGroundedValue?)option.Head() ?? new StringValue(defaultAction);
        }
        if (duplicatesOption is StringValue)
        {
            var action = duplicatesOption.StringValue;
            return action switch
            {
                // (use-any and unspecified are used in XSLT 3.0)
                "use-first" or "use-any" or "unspecified" => (x, y, cxt) => x,
                "use-last" => (x, y, cxt) => y,
                "combine" => (x, y, cxt) => x.Concatenate(y),
                "reject" => (x, y, cxt) => throw new XPathException("Duplicate key in map", duplicatesErrorCode),
                _ => throw new InvalidOperationException("Unknown duplicates action " + action),
            };
        }
        var combineOption = (IFunctionItem)duplicatesOption;
        return (x, y, cxt) => combineOption.Call(cxt!, [x, y]).Materialize();
    }

    private void Init(int version)
    {
        Register("merge", 1, e => e.Populate(() => new MapMerge(version), MapType.AnyMapType, One, 0)
            .Arg(0, MapType.AnyMapType, Star | Ins, null));

        var onDuplicatesCallbackType = new SpecificFunctionType(
            [SequenceType.AnySequence, SequenceType.AnySequence], SequenceType.AnySequence);
        var duplicatesKeywords =
            EnumerationUnionType.Of("reject", "use-first", "use-last", "use-any", "combine", "unspecified");
        // duplicates=unspecified is retained because that's what the XSLT 3.0 Rec incorrectly uses
        var duplicatesOptionType = SequenceType.MakeSequenceType(
            ChoiceItemType.Of(onDuplicatesCallbackType, duplicatesKeywords), StaticProperty.ExactlyOne);
        var mergeOptionDetails = new OptionsParameter(version);
        mergeOptionDetails.AddAllowedOption("duplicates", duplicatesOptionType, new StringValue("use-first"));
        Register("merge", 2, e => e.Populate(() => new MapMerge(version), MapType.AnyMapType, One, 0)
            .Arg(0, MapType.AnyMapType, Star, null)
            .Arg(1, MapType.AnyMapType, version >= 40 ? Opt : One, null)
            .SetOptionDetails(mergeOptionDetails));

        Register("put", 3, e => e.Populate(() => new MapPut(), MapType.AnyMapType, One, 0)
            .Arg(0, MapType.AnyMapType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.AnyAtomic, One | Abs, null)
            .Arg(2, AnyItemType.Instance, Star | Nav, null));

        Register("contains", 2, e => e.Populate(() => new MapContains(), BuiltInAtomicType.Boolean, One, 0)
            .Arg(0, MapType.AnyMapType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.AnyAtomic, One | Abs, null));

        Register("remove", 2, e => e.Populate(() => new MapRemove(), MapType.AnyMapType, One, AsArg0)
            .Arg(0, MapType.AnyMapType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.AnyAtomic, Star | Abs, null));

        Register("keys", 1, e => e.Populate(() => new MapKeys(), BuiltInAtomicType.AnyAtomic, Star, 0)
            .Arg(0, MapType.AnyMapType, One | Ins, null));

        Register("size", 1, e => e.Populate(() => new MapSize(), BuiltInAtomicType.Integer, One, 0)
            .Arg(0, MapType.AnyMapType, One | Ins, null));

        Register("entry", 2, e => e.Populate(() => new MapEntry(version), MapType.AnyMapType, One, 0)
            .Arg(0, BuiltInAtomicType.AnyAtomic, One | Abs, null)
            .Arg(1, AnyItemType.Instance, Star | Nav, null));

        Register("find", 2, e => e.Populate(() => new MapFind(), Arrays.ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, AnyItemType.Instance, Star | Ins, null)
            .Arg(1, BuiltInAtomicType.AnyAtomic, One | Abs, null));

        var actionType31 = new SpecificFunctionType(
            [SequenceType.SingleAtomic, SequenceType.AnySequence], SequenceType.AnySequence);
        var actionType40 = new SpecificFunctionType(
            [SequenceType.SingleAtomic, SequenceType.AnySequence, SequenceType.SingleInteger], SequenceType.AnySequence);
        Register("for-each", 2, e => e.Populate(() => new MapForEach(), AnyItemType.Instance, Star, 0)
            .Arg(0, MapType.AnyMapType, One | Ins, null)
            .Arg(1, version >= 40 ? actionType40 : actionType31, One | Ins, null));

        Register("get", 2, e => e.Populate(() => new MapGet(), AnyItemType.Instance, Star, 0)
            .Arg(0, MapType.AnyMapType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.AnyAtomic, One | Abs, null));
    }

    /// <inheritdoc/>
    public override NamespaceUri Namespace => NamespaceUri.MapFunctions;

    /// <inheritdoc/>
    public override string ConventionalPrefix => "map";

    /// <summary><c>map:contains($map, $key)</c>.</summary>
    public sealed class MapContains : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var map = (MapItem)arguments![0].Head()!;
            var key = (AtomicValue)arguments[1].Head()!;
            return BooleanValue.Get(map.Get(key) is not null);
        }
    }

    /// <summary><c>map:get($map, $key)</c>.</summary>
    /// <remarks>The Java's checks of record types (an XPath 4.0 feature) and its warnings for them aren't ported.</remarks>
    public sealed class MapGet : SystemFunction
    {
        /// <summary>The result item type: the map's value type, where known.</summary>
        /// <param name="args">The arguments.</param>
        public override IItemType GetResultItemType(Expression[] args)
        {
            if (args!.Length == 2 && args[0].ItemType is MapType mapType)
            {
                return mapType.ValueType.PrimaryType;
            }
            return base.GetResultItemType(args);
        }

        /// <summary>The cardinality: the map's value type's, allowing empty, where known.</summary>
        /// <param name="args">The arguments.</param>
        public override int GetCardinality(Expression[] args)
        {
            if (args![0].ItemType is MapType mapType && args.Length == 2)
            {
                return Cardinality.Union(mapType.ValueType.Cardinality, StaticProperty.AllowsZero);
            }
            return base.GetCardinality(args);
        }

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var map = (MapItem)arguments![0].Head()!;
            var key = (AtomicValue)arguments[1].Head()!;
            ISequence? value = map.Get(key);
            if (value is null)
            {
                return arguments.Length > 2 ? arguments[2] : EmptySequence.Instance;
            }
            return value;
        }
    }

    /// <summary><c>map:find($input, $key)</c>: the values for a key in all the maps found in a sequence, searching arrays and map values too.</summary>
    public sealed class MapFind : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var result = new List<IGroundedValue>();
            var key = (AtomicValue)arguments![1].Head()!;
            ProcessSequence(arguments[0], key, result);
            return new Arrays.SimpleArrayItem(result);
        }

        private static void ProcessSequence(ISequence input, AtomicValue key, List<IGroundedValue> result) =>
            SequenceTool.Supply(input.Iterate(), item =>
            {
                if (item is Arrays.ArrayItem array)
                {
                    foreach (var sequence in array.Members())
                    {
                        ProcessSequence(sequence, key, result);
                    }
                }
                else if (item is MapItem map)
                {
                    var value = map.Get(key);
                    if (value is not null)
                    {
                        result.Add(value);
                    }
                    foreach (var entry in map.KeyValuePairs())
                    {
                        ProcessSequence(entry.Value, key, result);
                    }
                }
            });
    }

    /// <summary><c>map:entry($key, $value)</c>.</summary>
    public sealed class MapEntry : SystemFunction
    {
        private readonly int _version;

        /// <summary>Creates the function.</summary>
        /// <param name="version">The XPath version, such as 31.</param>
        public MapEntry(int version) => _version = version;

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var key = (AtomicValue)arguments![0].Head()!;
            var value = arguments[1].Materialize();
            return new SingleEntryMap(key, value, _version);
        }

        /// <summary>The result item type: a map type from the key's and value's types.</summary>
        /// <param name="args">The arguments.</param>
        public override IItemType GetResultItemType(Expression[] args)
        {
            var ku = args![0].ItemType.AtomizedItemType;
            var ka = ku as IAtomicType ?? (IAtomicType)ku.PrimitiveItemType;
            return new MapType(ka, SequenceType.MakeSequenceType(args[1].ItemType, args[1].Cardinality));
        }

        /// <inheritdoc/>
        public override Elaborator GetElaborator() => new MapEntryElaborator();

        /// <summary>Evaluates <c>map:entry()</c>.</summary>
        public sealed class MapEntryElaborator : ItemElaborator
        {
            /// <inheritdoc/>
            public override ItemEvaluator ElaborateForItem()
            {
                var fnc = (SystemFunctionCall)Expression;
                var keyElab = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
                var card = fnc.GetArg(1).Cardinality;
                var version = fnc.RetainedStaticContext!.PackageData.HostLanguageVersion;
                if (Cardinality.AllowsMany(card))
                {
                    var valElab = fnc.GetArg(1).MakeElaborator().Eagerly();
                    return cxt => new SingleEntryMap((AtomicValue)keyElab(cxt)!, (IGroundedValue)valElab.Evaluate(cxt), version);
                }
                var itemElab = fnc.GetArg(1).MakeElaborator().ElaborateForItem();
                if (Cardinality.AllowsZero(card))
                {
                    return cxt =>
                    {
                        var val = itemElab(cxt);
                        return new SingleEntryMap((AtomicValue)keyElab(cxt)!, (IGroundedValue?)val ?? EmptySequence.Instance, version);
                    };
                }
                return cxt => new SingleEntryMap((AtomicValue)keyElab(cxt)!, itemElab(cxt)!, version);
            }
        }
    }

    /// <summary><c>map:for-each($map, $action)</c>.</summary>
    public sealed class MapForEach : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var map = (MapItem)arguments![0].Head()!;
            var fn = (IFunctionItem)arguments[1].Head()!;
            var results = new ZenoSequence();
            var position = 1;
            foreach (var pair in map.KeyValuePairs())
            {
                // (As in the Java, the position is supplied too, which a 3.1 action, of arity 2, ignores.)
                var seq = DynamicCall(fn, context, pair.Key, pair.Value, Int64Value.MakeIntegerValue(position++));
                var val = seq.Materialize();
                if (val.Length > 0)
                {
                    results = results.AppendSequence(val);
                }
            }
            return results;
        }
    }

    /// <summary><c>map:keys($map)</c>.</summary>
    public sealed class MapKeys : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var map = (MapItem)arguments![0].Head()!;
            if (map is SingleEntryMap sem)
            {
                return sem.Key;
            }
            return SequenceTool.ToLazySequence(map.Keys());
        }
    }

    /// <summary><c>map:merge($maps)</c> and <c>map:merge($maps, $options)</c>.</summary>
    public sealed class MapMerge : SystemFunction
    {
        private const string DuplicatesErrorCode = "FOJS0003";
        private readonly int _version;

        /// <summary>Creates the function.</summary>
        /// <param name="version">The XPath version, such as 31.</param>
        public MapMerge(int version) => _version = version;

        /// <summary>The XPath version the function follows, such as 31.</summary>
        internal int Version => _version;

        /// <summary>The result item type: from the maps' type, where known.</summary>
        /// <param name="args">The arguments.</param>
        public override IItemType GetResultItemType(Expression[] args)
        {
            var it = args![0].ItemType;
            if (ReferenceEquals(it, ErrorType.Instance))
            {
                return MapType.EmptyMapType;
            }
            if (it is MapType mt)
            {
                return new MapType(mt.KeyType, SequenceType.MakeSequenceType(mt.ValueType.PrimaryType, StaticProperty.AllowsZeroOrMore));
            }
            return base.GetResultItemType(args);
        }

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            OnDuplicatesAction? action = null;
            if (arguments!.Length > 1)
            {
                var options = (MapItem?)arguments[1].Head();
                if (options is not null && !options.IsEmpty)
                {
                    var version = RetainedStaticContext.PackageData.HostLanguageVersion;
                    var values = Details.OptionDetails!.ProcessSuppliedOptions(options, context, version);
                    action = GetDuplicatesCombiner(values, "use-first", DuplicatesErrorCode);
                }
            }
            action ??= GetDuplicatesCombiner([], "use-first", "FOJS0003");
            return MergeMaps(arguments[0].Iterate(), context, action, _version);
        }

        /// <summary>Merges maps.</summary>
        /// <param name="iter">The maps.</param>
        /// <param name="context">The dynamic context.</param>
        /// <param name="onDuplicates">What to do with duplicate keys, or null to make them an error.</param>
        /// <param name="version">The XPath version whose rules decide whether keys are the same.</param>
        /// <exception cref="XPathException">Duplicate keys.</exception>
        public static MapItem MergeMaps(ISequenceIterator iter, IXPathContext context, OnDuplicatesAction? onDuplicates, int version)
        {
            if (iter is null)
            {
                throw new ArgumentNullException(nameof(iter));
            }
            var firstMap = (MapItem?)iter.Next();
            if (firstMap is null)
            {
                return EmptyMap.GetInstance(version);
            }
            if (iter is SingletonIterator)
            {
                return firstMap;
            }
            MapItem? nextMap;
            if (firstMap is ExtensibleMap || firstMap is DeltaMap || firstMap.Size > 50)
            {
                while ((nextMap = (MapItem?)iter.Next()) is not null)
                {
                    foreach (var kvp in nextMap.KeyValuePairs())
                    {
                        var keyi = kvp.Key;
                        var existing = firstMap.Get(keyi);
                        if (existing is null)
                        {
                            firstMap = firstMap.Put(keyi, kvp.Value);
                        }
                        else if (onDuplicates is null)
                        {
                            throw new XPathException("Duplicate key " + Err.Depict(keyi) + " in map", "FOJS0003");
                        }
                        else
                        {
                            IGroundedValue newVal;
                            try
                            {
                                newVal = onDuplicates(existing, kvp.Value, context);
                            }
                            catch (XPathException e)
                            {
                                throw new XPathException("Duplicate key " + Err.Depict(keyi)
                                                         + " in map. First value: "
                                                         + Err.DepictSequence(existing) + "; second value: "
                                                         + Err.DepictSequence(kvp.Value), e).WithErrorCode(e.ErrorCodeQName);
                            }
                            firstMap = firstMap.Put(keyi, newVal);
                        }
                    }
                }
                return firstMap;
            }
            var builder = AbstractFixedMap.GetBuilder(version);
            builder.SetDuplicatesAction(onDuplicates);
            foreach (var kvp in firstMap.KeyValuePairs())
            {
                builder.Put(kvp.Key, kvp.Value);
            }
            while ((nextMap = (MapItem?)iter.Next()) is not null)
            {
                foreach (var kvp in nextMap.KeyValuePairs())
                {
                    builder.Put(kvp.Key, kvp.Value);
                }
            }
            return builder.GetCompletedMap(context);
        }

        /// <summary>With one argument, writes the default options as a second argument.</summary>
        /// <param name="call">The call.</param>
        /// <param name="output">Where to write.</param>
        public override void ExportAdditionalArguments(SystemFunctionCall call, Trace.ExpressionPresenter output)
        {
            if (call is null)
            {
                throw new ArgumentNullException(nameof(call));
            }
            if (call.Arity == 1)
            {
                var options = new StringMapBuilder(2);
                options.Put(new Str.Twine8("duplicates"), new StringValue("use-first"));
                Literal.ExportValue(options.GetCompletedMap(), output);
            }
        }

        /// <inheritdoc/>
        public override Elaborator GetElaborator() => new MapMergeElaborator();

        private sealed class MapMergeElaborator : ItemElaborator
        {
            public override ItemEvaluator ElaborateForItem()
            {
                var fnc = (SystemFunctionCall)Expression;
                var arity = fnc.Arity;
                var input = fnc.GetArg(0).MakeElaborator().ElaborateForPull();
                if (arity == 2)
                {
                    if (fnc.GetArg(1) is Literal optionsArg)
                    {
                        var optionsValue = optionsArg.GroundedValue;
                        var rawOptions = optionsValue.Length == 0 ? EmptyMap.Instance40 : (MapItem)optionsValue;
                        var version = rawOptions.SpecVersion;
                        var context = new EarlyEvaluationContext(Configuration);
                        var cookedOptions = fnc.TargetFunction.Details.OptionDetails!.ProcessSuppliedOptions(rawOptions, context, version);
                        var dupAction = GetDuplicatesCombiner(cookedOptions, "use-first", DuplicatesErrorCode);
                        return cxt => MergeMaps(input(cxt), cxt, dupAction, version);
                    }
                    var optionsEval = fnc.GetArg(1).MakeElaborator().ElaborateForItem();
                    var details = fnc.TargetFunction.Details.OptionDetails!;
                    var hostVersion = fnc.RetainedStaticContext!.PackageData.HostLanguageVersion;
                    return cxt =>
                    {
                        var maps = input(cxt);
                        var options = (MapItem?)optionsEval(cxt) ?? EmptyMap.Instance40;
                        var cookedOptions = details.ProcessSuppliedOptions(options, cxt, hostVersion);
                        var action = GetDuplicatesCombiner(cookedOptions, "use-first", "FOJS0003");
                        return MergeMaps(maps, cxt, action, hostVersion);
                    };
                }
                OnDuplicatesAction useFirst = (x, y, cxt) => x;
                // The Java passes 40 here, so a map merged in XPath 3.1 followed 4.0's rules for
                // keys; the port passes the function's version, as call() does (SAXON-BUGS.md, bug 32).
                var version1 = ((MapMerge)fnc.TargetFunction).Version;
                return cxt => MergeMaps(input(cxt), cxt, useFirst, version1);
            }
        }
    }

    /// <summary><c>map:put($map, $key, $value)</c>.</summary>
    public sealed class MapPut : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var baseMap = (MapItem)arguments![0].Head()!;
            var key = (AtomicValue)arguments[1].Head()!;
            var value = arguments[2].Materialize();
            return baseMap.Put(key, value);
        }

        /// <summary>The result item type: the map's type, if the new entry conforms to it.</summary>
        /// <param name="args">The arguments.</param>
        public override IItemType GetResultItemType(Expression[] args)
        {
            if (args![0].ItemType is MapType mapType)
            {
                var th = args[0].Configuration.TypeHierarchy;
                var keyType = mapType.KeyType;
                var valueType = mapType.ValueType;
                var newKeyType = args[1].ItemType;
                var newValueType = args[2].ItemType;
                var newValueCard = args[2].Cardinality;
                if (th.IsSubType(newKeyType, keyType) &&
                    th.IsSubType(newValueType, valueType.PrimaryType) &&
                    Cardinality.Subsumes(valueType.Cardinality, newValueCard))
                {
                    return args[0].ItemType;
                }
            }
            return base.GetResultItemType(args);
        }
    }

    /// <summary><c>map:remove($map, $keys)</c>.</summary>
    public sealed class MapRemove : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var map = (MapItem)arguments![0].Head()!;
            var iter = arguments[1].Iterate();
            for (var key = (AtomicValue?)iter.Next(); key is not null; key = (AtomicValue?)iter.Next())
            {
                map = map.Remove(key);
            }
            return map;
        }
    }

    /// <summary><c>map:size($map)</c>.</summary>
    public sealed class MapSize : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var map = (MapItem)arguments![0].Head()!;
            return new Int64Value(map.Size);
        }
    }
}
