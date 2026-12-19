// Ported from net/sf/saxon/functions/DeepEqual.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Tree.Tiny;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;
using Sagain.Z;

namespace Sagain.Functions;

/// <summary>
/// The function <c>fn:deep-equal()</c>: whether two sequences of atomic values, nodes, maps,
/// arrays and functions are deep-equal, under a collation.
/// </summary>
/// <remarks>
/// <para>
/// Saxon-HE registers <see cref="DeepEqual20"/>, which makes one of these for each call with
/// the XPath 2.0 and 3.1 rules (version 20); the XPath 4.0 rules (version 40, with the options
/// map) are here too, as in the Java, for when XPath 4.0 is ported.
/// </para>
/// <para>
/// Not ported: XPath 4.0's JNodes (<c>JNode</c>), and the unused <c>hashCodeOfNode</c> and <c>hashCodeOfSequence</c>.
/// </para>
/// </remarks>
internal class DeepEqual : CollatingFunctionFixed
{
    private readonly int _version;

    /// <summary>A function that makes a <see cref="DeepEqual"/> for an XPath version (20, 31 or 40).</summary>
    /// <param name="version">The version whose rules it follows.</param>
    public static Func<SystemFunction> MakeDeepEqual(int version) => () => new DeepEqual(version);

    /// <summary>A <see cref="DeepEqual"/> with the XPath 3.1 rules.</summary>
    public DeepEqual()
        : this(31)
    {
    }

    private DeepEqual(int version) => _version = version;

    /// <summary>The options XPath 4.0's <c>deep-equal()</c> takes, with their types and defaults. (Java <c>OPTION_DETAILS</c>.)</summary>
    public static OptionsParameter OptionDetails { get; } = MakeOptionDetails();

    private static OptionsParameter MakeOptionDetails()
    {
        var itemsEqualFn = new SpecificFunctionType(
            [SequenceType.SingleItem, SequenceType.SingleItem], BuiltInAtomicType.Boolean.ZeroOrOne()).ZeroOrOne();
        var o = new OptionsParameter(40);
        o.AddAllowedOption("base-uri", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("collation", SequenceType.SingleString);
        o.AddAllowedOption("comments", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("debug", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("id-property", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("idrefs-property", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("in-scope-namespaces", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("items-equal", itemsEqualFn, BooleanValue.False);
        o.AddAllowedOption("map-order", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("namespace-prefixes", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("nilled-property", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("ordered", SequenceType.SingleBoolean, BooleanValue.True);
        o.AddAllowedOption("processing-instructions", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("timezones", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("type-annotations", SequenceType.SingleBoolean, BooleanValue.False);
        o.AddAllowedOption("type-variety", SequenceType.SingleBoolean, BooleanValue.True);
        o.AddAllowedOption("typed-values", SequenceType.SingleBoolean, BooleanValue.True);

        o.AddAllowedOption("normalization-form", SequenceType.OptionalString, EmptySequence.Instance);
        o.SetAllowedValues("normalization-form", "FOJS0005", "NFC", "NFD", "NFKC", "NFKD");

        o.AddAllowedOption("unordered-elements", BuiltInAtomicType.QName.ZeroOrMore(), EmptySequence.Instance);

        o.AddAllowedOption("whitespace", SequenceType.OptionalString, new StringValue("preserve"));
        o.SetAllowedValues("whitespace", "FOJS0005", "preserve", "strip", "normalize");
        return o;
    }

    /// <summary>
    /// Makes the call with the collation as a third argument: the default collation if the
    /// call has none.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var newArgs = new Expression[3];
        newArgs[0] = arguments[0];
        newArgs[1] = arguments[1];
        if (arguments.Length < 3 || arguments[2] is DefaultedArgumentExpression)
        {
            newArgs[2] = new StringLiteral(RetainedStaticContext.DefaultCollationName);
        }
        else
        {
            newArgs[2] = arguments[2];
        }
        SetArity(3);
        return base.MakeFunctionCall(newArgs);
    }

    /// <summary>The settings of one comparison, from the options map.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: DeepEqual.DeepEqualOptions.")]
    public sealed class DeepEqualOptions
    {
        /// <summary>Whether base URIs must be the same.</summary>
        public bool BaseUriSignificant { get; set; }

        /// <summary>Whether comments count among children.</summary>
        public bool CommentsSignificant { get; set; }

        /// <summary>Whether to explain why two values aren't deep-equal.</summary>
        public bool Debug { get; set; }

        /// <summary>Whether the ID property must be the same.</summary>
        public bool IdSignificant { get; set; }

        /// <summary>Whether the IDREF property must be the same.</summary>
        public bool IdrefSignificant { get; set; }

        /// <summary>Whether elements' in-scope namespaces must be the same.</summary>
        public bool InScopeNamespacesSignificant { get; set; }

        /// <summary>Whether the order of maps' entries matters.</summary>
        public bool MapOrderSignificant { get; set; }

        /// <summary>Whether prefixes of names and QNames must be the same.</summary>
        public bool NamespacePrefixesSignificant { get; set; }

        /// <summary>The Unicode normalization form to apply to strings first, or null for none.</summary>
        public string? NormalizationForm { get; set; }

        /// <summary>Whether the nilled property must be the same.</summary>
        public bool NilledSignificant { get; set; }

        /// <summary>Whether whitespace is normalized in strings, and whitespace text nodes ignored.</summary>
        public bool NormalizeSpace { get; set; }

        /// <summary>Whether whitespace text nodes are ignored.</summary>
        public bool StripSpace { get; set; }

        /// <summary>Whether processing instructions count among children.</summary>
        public bool ProcessingInstructionsSignificant { get; set; }

        /// <summary>Whether the boundaries between adjacent text nodes matter (XPath 3.1: yes).</summary>
        public bool TextBoundariesSignificant { get; set; } = true;

        /// <summary>Whether date and time values must have the same timezone.</summary>
        public bool TimezonesSignificant { get; set; }

        /// <summary>Whether type annotations must be the same.</summary>
        public bool TypeAnnotationsSignificant { get; set; }

        /// <summary>Whether elements' types must be of the same variety.</summary>
        public bool TypeVarietySignificant { get; set; } = true;

        /// <summary>Whether typed values are compared (rather than string values).</summary>
        public bool TypedValuesSignificant { get; set; } = true;

        /// <summary>The names of the elements whose children are compared in any order.</summary>
        public ISet<StructuredQName> UnorderedElements { get; set; } = new HashSet<StructuredQName>();

        /// <summary>Whether the order of the top-level items matters.</summary>
        public bool OrderedTopLevel { get; set; } = true;

        /// <summary>The collation's URI.</summary>
        public string CollationName { get; set; }

        /// <summary>The collation.</summary>
        public IStringCollator StringCollator { get; set; }

        /// <summary>How two atomic values are compared.</summary>
        public Func<AtomicValue, AtomicValue, bool> Comparer { get; set; }

        /// <summary>The <c>items-equal</c> function, or null.</summary>
        public IFunctionItem? ItemsEqualFn { get; set; }

        /// <summary>The XPath version whose rules apply (20, 31 or 40).</summary>
        public int Version { get; set; }

        private static readonly string[] BooleanOptions =
        [
            "base-uri", "comments", "debug", "id-property", "idrefs-property",
            "in-scope-namespaces", "map-order",
            "namespace-prefixes", "nilled-property", "normalize-space",
            "ordered", "processing-instructions", "text-boundaries", "timezones",
            "type-annotations", "type-variety", "typed-values",
        ];

        /// <summary>The settings from an options map.</summary>
        /// <param name="map">The options.</param>
        /// <param name="context">The dynamic context.</param>
        /// <param name="version">The XPath version whose rules apply.</param>
        /// <exception cref="XPathException">An option is wrong, or the collation is unknown (FOCH0002).</exception>
        public DeepEqualOptions(MapItem map, IXPathContext context, int version)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }
            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            var values = OptionDetails.ProcessSuppliedOptions(map, context, 40);
            foreach (var option in BooleanOptions)
            {
                SetBooleanOption(values, option);
            }
            Version = version;
            var normForm = map.Get(new StringValue("normalization-form"));
            if (normForm is not null)
            {
                NormalizationForm = normForm.StringValue;
            }
            var whitespace = map.Get(new StringValue("whitespace"));
            if (whitespace is not null)
            {
                StripSpace = whitespace.StringValue == "strip";
                NormalizeSpace = whitespace.StringValue == "normalize";
            }
            var listedElements = map.Get(new StringValue("unordered-elements"));
            if (listedElements is not null)
            {
                UnorderedElements = new HashSet<StructuredQName>();
                var iter = listedElements.Iterate();
                for (IItem? item; (item = iter.Next()) is not null;)
                {
                    if (item is QNameValue qnv)
                    {
                        UnorderedElements.Add(qnv.StructuredQName);
                    }
                }
            }
            CollationName = values.TryGetValue("collation", out var collationItem)
                ? collationItem.StringValue
                : CodepointCollator.Instance.CollationUri;
            StringCollator = context.Configuration.GetCollation(CollationName)
                ?? throw new XPathException("Unknown collation " + CollationName, "FOCH0002");
            var collator = StringCollator;
            if (version < 40)
            {
                var ac = GenericAtomicComparer.MakeAtomicComparer(
                    BuiltInAtomicType.AnyAtomic, BuiltInAtomicType.AnyAtomic, collator, version, context);
                Comparer = ac.ComparesEqual;
            }
            else
            {
                Comparer = (a, b) =>
                {
                    var implicitTimezone = context.ImplicitTimezone;
                    return Equals(a.GetXPathMatchKey(collator, implicitTimezone, 40),
                                  b.GetXPathMatchKey(collator, implicitTimezone, 40));
                };
            }
            if (NormalizeSpace || NormalizationForm is not null)
            {
                var baseComparer = Comparer;
                var normalizeSpace = NormalizeSpace;
                var normalizationForm = NormalizationForm;
                Comparer = (v0, v1) =>
                {
                    if (v0 is StringValue && v1 is StringValue)
                    {
                        var u0 = v0.UnicodeStringValue;
                        var u1 = v1.UnicodeStringValue;
                        if (normalizeSpace)
                        {
                            u0 = Whitespace.CollapseWhitespace(u0);
                            u1 = Whitespace.CollapseWhitespace(u1);
                        }
                        if (normalizationForm is not null)
                        {
                            u0 = StringView.Of(NormalizeUnicode.Normalize(u0.ToString(), normalizationForm));
                            u1 = StringView.Of(NormalizeUnicode.Normalize(u1.ToString(), normalizationForm));
                        }
                        return collator.ComparesEqual(u0, u1);
                    }
                    return baseComparer(v0, v1);
                };
            }
            var itemsEqual = map.Get(new StringValue("items-equal"));
            if (itemsEqual is not null)
            {
                ItemsEqualFn = (IFunctionItem?)itemsEqual.Head();
            }
            // In 3.1, comments and processing instructions are ignored, but boundaries between
            // text nodes are not. So <a>x<?pi?>y</a> is not deep-equal to <a>xy</a>, not because
            // of the presence of the processing instruction, but because the number of text nodes
            // is different. This crazy rule disappears in 4.0.
            TextBoundariesSignificant = version < 40;
        }

        private void SetBooleanOption(Dictionary<string, IGroundedValue> map, string optionName)
        {
            if (!map.TryGetValue(optionName, out var value))
            {
                return;
            }
            var booleanValue = ExpressionTool.EffectiveBooleanValue(value.Iterate());
            switch (optionName)
            {
                case "base-uri":
                    BaseUriSignificant = booleanValue;
                    return;
                case "comments":
                    CommentsSignificant = booleanValue;
                    return;
                case "debug":
                    Debug = booleanValue;
                    return;
                case "id-property":
                    IdSignificant = booleanValue;
                    return;
                case "idrefs-property":
                    IdrefSignificant = booleanValue;
                    return;
                case "in-scope-namespaces":
                    InScopeNamespacesSignificant = booleanValue;
                    return;
                case "map-order":
                    MapOrderSignificant = booleanValue;
                    return;
                case "namespace-prefixes":
                    NamespacePrefixesSignificant = booleanValue;
                    return;
                case "nilled-property":
                    NilledSignificant = booleanValue;
                    return;
                case "normalize-space":
                    NormalizeSpace = booleanValue;
                    return;
                case "ordered":
                    OrderedTopLevel = booleanValue;
                    return;
                case "processing-instructions":
                    ProcessingInstructionsSignificant = booleanValue;
                    return;
                case "timezones":
                    TimezonesSignificant = booleanValue;
                    return;
                case "type-annotations":
                    TypeAnnotationsSignificant = booleanValue;
                    return;
                case "type-variety":
                    TypeVarietySignificant = booleanValue;
                    return;
                case "typed-values":
                    TypedValuesSignificant = booleanValue;
                    return;
                default:
                    throw new ArgumentException(optionName);
            }
        }
    }

    // A hash code for an item, used when comparing unordered sequences: items that are
    // deep-equal must have the same hash code.
    private static long Hash(IItem item, DeepEqualOptions options)
    {
        if (options.ItemsEqualFn is not null)
        {
            // We can't do any useful hashing for this case, so all items get the same hash code
            return 1L;
        }
        return item.Genre switch
        {
            Genre.Atomic => (0x01L << 56) | (long)AtomicHashCode((AtomicValue)item, options),
            Genre.XNode => (0x02L << 56) | (long)NodeHashCode((INodeInfo)item, options),
            Genre.Map => (0x03L << 56) | (long)((MapItem)item).Size, // TODO: improve this
            Genre.Array => (0x04L << 56) | (long)((Ma.Arrays.ArrayItem)item).ArrayLength, // TODO: improve this
            Genre.Function => (0x05L << 56) | (long)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item),
            _ => (0x06L << 56) | (long)((IAnyExternalObject)item).WrappedObject.GetHashCode(),
        };
    }

    // SAXON-BUGS.md 43: the Java hashes every atomic value by its map key, but a map key
    // ignores the collation, the string normalization options and the implicit timezone, which
    // deep-equal() doesn't; so values that are deep-equal ('a' and 'A' under a case-blind
    // collation) could fall in different buckets. The port uses the map key only where it
    // agrees with deep-equal(), and one bucket for the rest.
    private static int AtomicHashCode(AtomicValue value, DeepEqualOptions options)
    {
        if (value is CalendarValue
            || (value is StringValue
                && (options.NormalizeSpace || options.NormalizationForm is not null || options.StringCollator is not CodepointCollator)))
        {
            return 0;
        }
        return value.AsMapKey(options.Version)!.GetHashCode();
    }

    private static Dictionary<long, List<IItem>> MakeHashMap(ISequenceIterator iter, DeepEqualOptions options)
    {
        var result = new Dictionary<long, List<IItem>>();
        for (IItem? item; (item = iter.Next()) is not null;)
        {
            var itemHash = Hash(item, options);
            if (!result.TryGetValue(itemHash, out var bucket))
            {
                bucket = [];
                result[itemHash] = bucket;
            }
            bucket.Add(item);
        }
        return result;
    }

    private static bool CartesianCompare(List<IItem> list0, List<IItem> list1, IXPathContext context, DeepEqualOptions options)
    {
        if (list0.Count != list1.Count)
        {
            return false;
        }
        var matched = new IntHashSet();
        foreach (var i0 in list0)
        {
            var matchPos = -1;
            for (var j = 0; j < list1.Count; j++)
            {
                if (!matched.Contains(j))
                {
                    var iter0 = SingletonIterator.MakeIterator(i0);
                    var iter1 = SingletonIterator.MakeIterator(list1[j]);
                    if (DeepEqualSequences(iter0, iter1, context, options))
                    {
                        matchPos = j;
                        matched.Add(j);
                        break;
                    }
                }
            }
            if (matchPos == -1)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Whether two sequences are deep-equal. (Java <c>deepEqual(SequenceIterator, …)</c>.)</summary>
    /// <param name="op1">The first sequence.</param>
    /// <param name="op2">The second sequence.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="options">The settings.</param>
    /// <exception cref="XPathException">A function item can't be compared (FOTY0015), or evaluating a sequence fails.</exception>
    public static bool DeepEqualSequences(ISequenceIterator op1, ISequenceIterator op2,
                                          IXPathContext context, DeepEqualOptions options)
    {
        if (op1 is null)
        {
            throw new ArgumentNullException(nameof(op1));
        }
        if (op2 is null)
        {
            throw new ArgumentNullException(nameof(op2));
        }
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        if (!options.OrderedTopLevel)
        {
            // Group the items into hash buckets, then do N*N comparison within each hash bucket.
            // The hashing is chosen (a) to be reasonably fast, and (b) to ignore anything that varies
            // depending on the comparison options
            var hashMap1 = MakeHashMap(op1, options);
            var hashMap2 = MakeHashMap(op2, options);
            if (hashMap1.Count != hashMap2.Count)
            {
                return false;
            }
            options.OrderedTopLevel = true;
            foreach (var bucket1 in hashMap1)
            {
                if (!hashMap2.TryGetValue(bucket1.Key, out var list2))
                {
                    return false;
                }
                if (!CartesianCompare(bucket1.Value, list2, context, options))
                {
                    return false;
                }
            }
            return true;
        }

        var result = true;
        string? reason = null;

        try
        {
            op1 = MergeAdjacentTextNodes(op1);
            op2 = MergeAdjacentTextNodes(op2);
            var pos1 = 0;
            var pos2 = 0;
            while (true)
            {
                var item1 = op1.Next();
                var item2 = op2.Next();

                if (item1 is null && item2 is null)
                {
                    break;
                }

                pos1++;
                pos2++;

                if (item1 is null || item2 is null)
                {
                    result = false;
                    reason = item1 is null
                        ? "Second sequence is longer (first sequence length = " + pos2 + ")"
                        : "First sequence is longer (second sequence length = " + pos1 + ")";
                    if (item1 is WhitespaceTextImpl || item2 is WhitespaceTextImpl)
                    {
                        reason += " (the first extra node is whitespace text)";
                    }
                    break;
                }

                if (options.ItemsEqualFn is not null && !(item1 is INodeInfo && item2 is INodeInfo))
                {
                    // Skip the callback if both items are nodes, as it will be done later
                    var comparison = options.ItemsEqualFn.Call(context, [item1, item2]);
                    if (comparison.Head() is BooleanValue bv)
                    {
                        if (!bv.BoolValue)
                        {
                            return false;
                        }
                        continue;
                    }
                }

                if (item1 is IFunctionItem || item2 is IFunctionItem)
                {
                    if (!(item1 is IFunctionItem f1 && item2 is IFunctionItem f2))
                    {
                        reason = "if one item is a function then both must be functions (position " + pos1 + ")";
                        result = false;
                        break;
                    }
                    // two maps or arrays can be deep-equal
                    if (!f1.DeepEqual40(f2, context, options))
                    {
                        result = false;
                        reason = "functions at position " + pos1 + " differ";
                        break;
                    }
                    continue;
                }

                if (item1 is ObjectValue || item2 is ObjectValue)
                {
                    if (!item1.Equals(item2))
                    {
                        return false;
                    }
                    continue;
                }

                if (item1 is INodeInfo n1 && item2 is INodeInfo n2)
                {
                    var message = DeepEqualNodes(n1, n2, context, options);
                    if (message is not null)
                    {
                        result = false;
                        reason = "nodes at position " + pos1 + " differ: " + message;
                        break;
                    }
                    continue;
                }

                if (item2 is INodeInfo)
                {
                    result = false;
                    reason = "comparing an atomic value to a node at position " + pos1;
                    break;
                }
                // Compare two atomic values
                var av1 = (AtomicValue)item1;
                var av2 = (AtomicValue)item2;
                if (av1.IsNaN && av2.IsNaN)
                {
                    // treat as equal, no action
                }
                else if (!options.Comparer(av1, av2))
                {
                    result = false;
                    reason = "atomic values at position " + pos1 + " differ";
                    break;
                }
                if (options.TypeAnnotationsSignificant && !av1.ItemType.Equals(av2.ItemType))
                {
                    result = false;
                    reason = "atomic values at position " + pos1 + " have different type annotations";
                    break;
                }
                if (options.NamespacePrefixesSignificant
                    && av1 is QualifiedNameValue q1
                    && av2 is QualifiedNameValue q2
                    && q1.StructuredQName.Prefix != q2.StructuredQName.Prefix)
                {
                    result = false;
                    reason = "QName values at position " + pos1 + " have different namespace prefixes";
                    break;
                }
                if (options.TimezonesSignificant
                    && av1 is CalendarValue c1
                    && av2 is CalendarValue c2
                    && c1.TimezoneInMinutes != c2.TimezoneInMinutes)
                {
                    result = false;
                    reason = "Values at position " + pos1 + " have different timezone";
                    break;
                }
            }
        }
        catch (InvalidCastException)
        {
            // this will happen if the sequences contain non-comparable values
            // comparison errors are masked
            result = false;
            reason = "sequences contain non-comparable values";
        }

        if (!result)
        {
            Explain(context.ErrorReporter, reason!, options, null, null);
        }

        return result;
    }

    /// <summary>
    /// Whether two nodes are deep-equal: null if they are, otherwise why not. (Java
    /// <c>deepEqual(NodeInfo, …)</c>.)
    /// </summary>
    /// <param name="n1">The first node.</param>
    /// <param name="n2">The second node.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="options">The settings.</param>
    /// <exception cref="XPathException">Comparing typed values fails.</exception>
    public static string? DeepEqualNodes(INodeInfo n1, INodeInfo n2, IXPathContext context, DeepEqualOptions options)
    {
        if (n1 is null)
        {
            throw new ArgumentNullException(nameof(n1));
        }
        if (n2 is null)
        {
            throw new ArgumentNullException(nameof(n2));
        }
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        // The comparison recurses once for each level of the trees
        StackGuard.Check(StackGuard.TreeTooDeep);
        if (options.ItemsEqualFn is not null)
        {
            var comparison = options.ItemsEqualFn.Call(context, [n1, n2]);
            if (comparison.Head() is BooleanValue bv)
            {
                const string reason = "Two nodes are deemed not equal by the items-equal callback function";
                if (!bv.BoolValue)
                {
                    Explain(context.ErrorReporter, reason, options, n1, n2);
                    return reason;
                }
                return null;
            }
        }

        // shortcut: a node is always deep-equal to itself
        if (n1.Equals(n2))
        {
            return null;
        }

        if (n1.NodeKind != n2.NodeKind)
        {
            var reason = "node kinds differ: comparing " + ShowKind(n1) + " to " + ShowKind(n2);
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }

        if (options.BaseUriSignificant && !Equals(n1.BaseUri, n2.BaseUri))
        {
            var reason = "base URIs differ: comparing " + n1.BaseUri + " to " + n2.BaseUri;
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }

        if (options.TypeAnnotationsSignificant && !Equals(n1.SchemaType, n2.SchemaType))
        {
            const string reason = "nodes have different type annotations";
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }

        switch (n1.NodeKind)
        {
            case SaxonType.Element:
                {
                    var reason = CompareElements(n1, n2, context, options, out var done);
                    if (done)
                    {
                        return reason;
                    }
                    return CompareChildren(n1, n2, context, options);
                }
            case SaxonType.Document:
                return CompareChildren(n1, n2, context, options);

            case SaxonType.Attribute:
                {
                    if (!Navigator.HaveSameName(n1, n2))
                    {
                        // SAXON-BUGS.md 42: the Java names the first attribute twice
                        var reason = "attribute names differ: " +
                                     NameOfNode.MakeName(n1).StructuredQName.EQName +
                                     " != " + NameOfNode.MakeName(n2).StructuredQName.EQName;
                        Explain(context.ErrorReporter, reason, options, n1, n2);
                        return reason;
                    }
                    if (options.NamespacePrefixesSignificant && n1.Prefix != n2.Prefix)
                    {
                        var reason = "attribute prefixes differ: " + n1.Prefix + " != " + n2.Prefix;
                        Explain(context.ErrorReporter, reason, options, n1, n2);
                        return reason;
                    }
                    if (options.TypeAnnotationsSignificant && !Equals(n1.SchemaType, n2.SchemaType))
                    {
                        const string reason = "attributes have different type annotations";
                        Explain(context.ErrorReporter, reason, options, n1, n2);
                        return reason;
                    }
                    var ar = options.TypedValuesSignificant
                        ? DeepEqualSequences(n1.Atomize().Iterate(), n2.Atomize().Iterate(), context, options)
                        : options.Comparer(new StringValue(n1.UnicodeStringValue), new StringValue(n2.UnicodeStringValue));
                    if (!ar)
                    {
                        const string reason = "attribute values differ";
                        Explain(context.ErrorReporter, reason, options, n1, n2);
                        return reason;
                    }
                    if (options.IdSignificant && n1.IsId != n2.IsId)
                    {
                        const string reason = "one attribute is an ID, the other is not";
                        Explain(context.ErrorReporter, reason, options, n1, n2);
                        return reason;
                    }
                    if (options.IdrefSignificant && n1.IsIdref != n2.IsIdref)
                    {
                        const string reason = "one attribute is an IDREF, the other is not";
                        Explain(context.ErrorReporter, reason, options, n1, n2);
                        return reason;
                    }
                    return null;
                }

            case SaxonType.ProcessingInstruction:
            case SaxonType.Namespace:
                if (n1.LocalPart != n2.LocalPart)
                {
                    var reason = SaxonType.DisplayTypeName(n1) + " names differ";
                    Explain(context.ErrorReporter, reason, options, n1, n2);
                    return reason;
                }
                return CompareTextual(n1, n2, context, options);

            case SaxonType.Text:
            case SaxonType.Comment:
                return CompareTextual(n1, n2, context, options);

            default:
                throw new ArgumentException("Unknown node kind");
        }
    }

    // The element-specific checks: sets done if they decide the answer (the reason, or null if equal).
    private static string? CompareElements(INodeInfo n1, INodeInfo n2, IXPathContext context, DeepEqualOptions options, out bool done)
    {
        done = true;
        if (!Navigator.HaveSameName(n1, n2))
        {
            var reason = "element names differ: " + NameOfNode.MakeName(n1).StructuredQName.EQName +
                         " != " + NameOfNode.MakeName(n2).StructuredQName.EQName;
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }
        if (options.NamespacePrefixesSignificant && n1.Prefix != n2.Prefix)
        {
            var reason = "element prefixes differ: " + n1.Prefix + " != " + n2.Prefix;
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }
        if (options.InScopeNamespacesSignificant && !Equals(n1.AllNamespaces, n2.AllNamespaces))
        {
            var reason = "in-scope namespaces differ: " + n1.AllNamespaces + " versus " + n2.AllNamespaces;
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }
        var a1 = n1.IterateAttributeAxis(AnyGNode.Instance);
        var a2 = n2.IterateAttributeAxis(AnyGNode.Instance);
        if (!SequenceTool.SameLength(a1, a2))
        {
            const string reason = "elements have different number of attributes";
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }
        a1 = n1.IterateAttributeAxis(AnyGNode.Instance);
        for (INodeInfo? att1; (att1 = (INodeInfo?)a1.Next()) is not null;)
        {
            var a2Iter = n2.IterateAttributeAxis(new PortableNamedXNodeType(SaxonType.Attribute, att1.QName));
            if (a2Iter.Next() is not INodeInfo att2)
            {
                var reason = "one element has an attribute " +
                             NameOfNode.MakeName(att1).StructuredQName.EQName + ", the other does not";
                Explain(context.ErrorReporter, reason, options, n1, n2);
                return reason;
            }
            var attReason = DeepEqualNodes(att1, att2, context, options);
            if (attReason is not null)
            {
                var reason = "elements have different values for the attribute " +
                             NameOfNode.MakeName(att1).StructuredQName.EQName + " - " + attReason;
                Explain(context.ErrorReporter, reason, options, n1, n2);
                return reason;
            }
        }
        if (options.InScopeNamespacesSignificant)
        {
            var nm1 = n1.AllNamespaces;
            var nm2 = n2.AllNamespaces;
            if (!Equals(nm1, nm2))
            {
                var reason = "elements have different in-scope namespaces: " + nm1 + " versus " + nm2;
                Explain(context.ErrorReporter, reason, options, n1, n2);
                return reason;
            }
        }

        if (options.TypeAnnotationsSignificant && !Equals(n1.SchemaType, n2.SchemaType))
        {
            const string reason = "elements have different type annotation";
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }

        var type1 = n1.SchemaType!;
        var type2 = n2.SchemaType!;
        if (options.TypeVarietySignificant)
        {
            if (type1.IsComplexType != type2.IsComplexType)
            {
                const string reason = "one element has complex type, the other simple";
                Explain(context.ErrorReporter, reason, options, n1, n2);
                return reason;
            }
            if (type1.IsComplexType)
            {
                var variety1 = ((IComplexType)type1).Variety;
                var variety2 = ((IComplexType)type2).Variety;
                if (variety1 != variety2)
                {
                    const string reason = "both elements have complex type, but a different variety";
                    Explain(context.ErrorReporter, reason, options, n1, n2);
                    return reason;
                }
            }
        }

        if (options.TypedValuesSignificant)
        {
            var isSimple1 = type1.IsSimpleType || ((IComplexType)type1).IsSimpleContent;
            var isSimple2 = type2.IsSimpleType || ((IComplexType)type2).IsSimpleContent;
            if (options.TypeVarietySignificant && isSimple1 != isSimple2)
            {
                const string reason = "one element has a simple type, the other does not";
                Explain(context.ErrorReporter, reason, options, n1, n2);
                return reason;
            }
            if (isSimple1 && isSimple2)
            {
                var typedValueComparison = DeepEqualSequences(n1.Atomize().Iterate(), n2.Atomize().Iterate(), context, options);
                return typedValueComparison ? null : "typed values of elements differ";
            }
        }

        if (options.IdSignificant && n1.IsId != n2.IsId)
        {
            const string reason = "one element is an ID, the other is not";
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }
        if (options.IdrefSignificant && n1.IsIdref != n2.IsIdref)
        {
            const string reason = "one element is an IDREF, the other is not";
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }
        if (options.NilledSignificant && n1.IsNilled != n2.IsNilled)
        {
            const string reason = "one element is nilled, the other is not";
            Explain(context.ErrorReporter, reason, options, n1, n2);
            return reason;
        }

        if (options.UnorderedElements.Contains(NameOfNode.MakeName(n1).StructuredQName))
        {
            return HasSameChildrenUnordered(n1, n2, options, context);
        }
        done = false;
        return null;
    }

    // The children of two elements or documents, in order (the Java's fall-through to DOCUMENT).
    private static string? CompareChildren(INodeInfo n1, INodeInfo n2, IXPathContext context, DeepEqualOptions options)
    {
        var c1 = n1.IterateChildAxis(NodePredicateLambda.Of(node => !IsIgnorable((INodeInfo)node, options)));
        var c2 = n2.IterateChildAxis(NodePredicateLambda.Of(node => !IsIgnorable((INodeInfo)node, options)));

        if (!options.TextBoundariesSignificant)
        {
            c1 = MergeAdjacentTextNodes(c1);
            c2 = MergeAdjacentTextNodes(c2);
        }

        while (true)
        {
            var d1 = (INodeInfo?)c1.Next();
            var d2 = (INodeInfo?)c2.Next();
            if (d1 is null || d2 is null)
            {
                if (!ReferenceEquals(d1, d2))
                {
                    var message = "the first operand contains a node with " +
                                  (d1 is null ? "fewer" : "more") +
                                  " children than the second";
                    if (d1 is WhitespaceTextImpl || d2 is WhitespaceTextImpl)
                    {
                        message += " (the first extra child is whitespace text)";
                    }
                    Explain(context.ErrorReporter, message, options, n1, n2);
                    return message;
                }
                return null;
            }
            var recursiveResult = DeepEqualNodes(d1, d2, context, options);
            if (recursiveResult is not null)
            {
                return recursiveResult;
            }
        }
    }

    // Text, comment, processing instruction and namespace nodes: their string values.
    private static string? CompareTextual(INodeInfo n1, INodeInfo n2, IXPathContext context, DeepEqualOptions options)
    {
        var vr = CompareStrings(n1.StringValue, n2.StringValue, options);
        if (vr)
        {
            return null;
        }
        if (!options.Debug)
        {
            return "atomized values differ";
        }
        var v1 = n1.StringValue;
        var v2 = n2.StringValue;
        var message = "";
        if (v1.Length != v2.Length)
        {
            message = "lengths (" + v1.Length + "," + v2.Length + ")";
        }
        if (v1.Length < 10 && v2.Length < 10)
        {
            message = " (\"" + v1 + "\" vs \"" + v2 + "\")";
        }
        else
        {
            var min = Math.Min(v1.Length, v2.Length);
            if (string.Equals(v1.Substring(0, min), v2.Substring(0, min), StringComparison.Ordinal))
            {
                message += " different at char " + min + "(\"" +
                           StringTool.DiagnosticDisplay((v1.Length > v2.Length ? v1 : v2).Substring(min)) + "\")";
            }
            else if (v1[0] != v2[0])
            {
                message += " different at start " + "(\"" +
                           v1.Substring(0, Math.Min(v1.Length, 10)) + "\", \"" +
                           v2.Substring(0, Math.Min(v2.Length, 10)) + "\")";
            }
            else
            {
                for (var i = 1; i < min; i++)
                {
                    if (!string.Equals(v1.Substring(0, i), v2.Substring(0, i), StringComparison.Ordinal))
                    {
                        message += " different at char " + (i - 1) + "(\"" +
                                   v1.Substring(i - 1, Math.Min(v1.Length, i + 10) - (i - 1)) + "\", \"" +
                                   v2.Substring(i - 1, Math.Min(v2.Length, i + 10) - (i - 1)) + "\")";
                        break;
                    }
                }
            }
        }
        Explain(context.ErrorReporter, SaxonType.DisplayTypeName(n1) + " values differ (" + Navigator.GetPath(n1) + ", " + Navigator.GetPath(n2) + "): " +
                message, options, n1, n2);
        return message;
    }

    // Whether the children of one node are deep-equal to some permutation of the children of
    // another: null if so, otherwise why not.
    private static string? HasSameChildrenUnordered(INodeInfo e0, INodeInfo e1, DeepEqualOptions options, IXPathContext context)
    {
        var children0 = new List<INodeInfo>();
        var children1 = new List<INodeInfo>();

        var children0Iter = e0.IterateChildAxis(null);
        for (INodeInfo? c0; (c0 = (INodeInfo?)children0Iter.Next()) is not null;)
        {
            if (!IsIgnorable(c0, options))
            {
                children0.Add(c0);
            }
        }

        var children1Iter = e1.IterateChildAxis(null);
        for (INodeInfo? c1; (c1 = (INodeInfo?)children1Iter.Next()) is not null;)
        {
            if (!IsIgnorable(c1, options))
            {
                children1.Add(c1);
            }
        }

        if (children0.Count != children1.Count)
        {
            return "Number of children differs: " + children0.Count + " vs. " + children1.Count;
        }

        var hashcodes1 = new List<int>(children1.Count);
        var hashSet = new IntHashSet();
        foreach (var nodeInfo in children1)
        {
            var hash = NodeHashCode(nodeInfo, options);
            hashSet.Add(hash);
            hashcodes1.Add(hash);
        }

        foreach (var c0 in children0)
        {
            var hash = NodeHashCode(c0, options);
            if (!hashSet.Contains(hash))
            {
                return "Node found among first node's children with no counterpart among the second node's children";
            }
            var found = -1;
            for (var j = 0; j < hashcodes1.Count; j++)
            {
                if (hash == hashcodes1[j] && DeepEqualNodes(c0, children1[j], context, options) is null)
                {
                    found = j;
                    break;
                }
            }
            if (found >= 0)
            {
                children1.RemoveAt(found);
                hashcodes1.RemoveAt(found);
            }
            else
            {
                return "Node found among first node's children with no counterpart among the second node's children";
            }
        }
        return null;
    }

    private static int NodeHashCode(INodeInfo node, DeepEqualOptions options)
    {
        // If there's a user-defined items-equal callback, hashing isn't possible
        if (options.ItemsEqualFn is not null)
        {
            return 1;
        }
        // Keep it simple for now - independent of the options. SAXON-BUGS.md 43: the Java
        // also hashes the string value (with its whitespace normalized), which deep-equal()
        // may compare under a collation or a normalization form; the port leaves it out.
        return (node.NodeKind << 24)
               ^ (node.HasFingerprint ? node.Fingerprint : node.Configuration.NamePool.AllocateFingerprint(node.NamespaceUri, node.LocalPart))
               ^ (node.Attributes().Count << 10);
    }

    private static bool CompareStrings(string s1, string s2, DeepEqualOptions options)
    {
        if (options.NormalizeSpace)
        {
            s1 = Whitespace.CollapseWhitespace(s1);
            s2 = Whitespace.CollapseWhitespace(s2);
        }
        if (options.NormalizationForm is not null)
        {
            try
            {
                s1 = NormalizeUnicode.Normalize(s1, options.NormalizationForm);
                s2 = NormalizeUnicode.Normalize(s2, options.NormalizationForm);
            }
            catch (XPathException)
            {
                return false;
            }
        }
        return options.StringCollator.ComparesEqual(StringView.Of(s1), StringView.Of(s2));
    }

    private static bool IsIgnorable(INodeInfo node, DeepEqualOptions options)
    {
        var kind = node.NodeKind;
        if (kind == SaxonType.Comment)
        {
            return !options.CommentsSignificant;
        }
        if (kind == SaxonType.ProcessingInstruction)
        {
            return !options.ProcessingInstructionsSignificant;
        }
        if (kind == SaxonType.Text)
        {
            return (options.StripSpace || options.NormalizeSpace) &&
                   Whitespace.IsAllWhite(node.UnicodeStringValue) &&
                   !IsWithinXmlSpacePreserve(node);
        }
        return false;
    }

    private static bool IsWithinXmlSpacePreserve(INodeInfo? node)
    {
        while (node is not null)
        {
            var att = node.GetAttributeValue(NamespaceUri.Xml, "space");
            if (att is not null)
            {
                return Whitespace.NormalizeTokens(att) == "preserve";
            }
            node = (INodeInfo?)node.Parent;
        }
        return false;
    }

    // The Java reports this to the error reporter as a warning, when the debug option is set.
    private static void Explain(IErrorReporter reporter, string message, DeepEqualOptions options, INodeInfo? n1, INodeInfo? n2)
    {
        if (options.Debug)
        {
            reporter.Report(new XmlProcessingIncident("deep-equal() " +
                                                      (n1 is not null && n2 is not null
                                                          ? "comparing " + Navigator.GetPath(n1) + " to " + Navigator.GetPath(n2) + ": "
                                                          : ": ") +
                                                      message).AsWarning());
        }
    }

    private static string ShowKind(IItem item) =>
        item is INodeInfo { NodeKind: SaxonType.Text } && Whitespace.IsAllWhite(item.UnicodeStringValue)
            ? "whitespace text() node"
            : SaxonType.DisplayTypeName(item);

    private static ListIterator<IItem> MergeAdjacentTextNodes(ISequenceIterator input)
    {
        var items = new List<IItem>(20);
        var prevIsText = false;
        var textBuffer = new UnicodeBuilder();
        Configuration? config = null;
        while (true)
        {
            var next = input.Next();
            if (next is null)
            {
                break;
            }
            if (next is INodeInfo { NodeKind: SaxonType.Text } textNode)
            {
                config ??= textNode.Configuration;
                textBuffer.Accept(next.UnicodeStringValue);
                prevIsText = true;
            }
            else
            {
                if (prevIsText)
                {
                    items.Add(MakeTextNode(config!, textBuffer.ToUnicodeString()));
                    textBuffer.Clear();
                }
                prevIsText = false;
                items.Add(next);
            }
        }
        if (prevIsText)
        {
            items.Add(MakeTextNode(config!, textBuffer.ToUnicodeString()));
        }
        return new ListIterator<IItem>(items);
    }

    private static Orphan MakeTextNode(Configuration config, UnicodeString value)
    {
        var textNode = new Orphan(config);
        textNode.SetNodeKind(SaxonType.Text);
        textNode.SetStringValue(value);
        return textNode;
    }

    /// <summary>
    /// Calls the function: the third argument is the collation's name (or, in XPath 4.0, a map of
    /// options); without it, the default collation.
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The two sequences, and the collation or options.</param>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var optionsArg = arguments.Length >= 3 ? arguments[2].Head() : null;
        MapItem options;
        if (optionsArg is null)
        {
            options = new SingleEntryMap(new StringValue("collation"),
                                         new StringValue(RetainedStaticContext.DefaultCollationName),
                                         40);
        }
        else if (optionsArg is StringValue sv)
        {
            options = new SingleEntryMap(new StringValue("collation"), sv, 40);
        }
        else
        {
            options = (MapItem)optionsArg;
        }
        var eqOptions = new DeepEqualOptions(options, context, _version);
        var b = DeepEqualSequences(arguments[0].Iterate(), arguments[1].Iterate(), context, eqOptions);
        return BooleanValue.Get(b);
    }
}
