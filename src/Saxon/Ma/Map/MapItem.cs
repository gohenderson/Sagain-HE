// Ported from net/sf/saxon/ma/map/MapItem.java (Saxon-HE 13.1).
// Copyright (c) 2011-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Expr;
using Saxon.Expr.Sort;
using Saxon.Functions;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Str;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Ma.Map;

/// <summary>
/// A map in XDM: an immutable set of key-value pairs, where no two keys are the same key (by
/// the "same key" rules, through <see cref="AtomicValue.AsMapKey"/>). A map is also a function
/// item of arity one, from a key to its value.
/// </summary>
/// <remarks>
/// Not ported: <c>deepEquals</c> (see <see cref="IFunctionItem"/>), <c>getWithPlan</c> (unused in the Java), and <c>getAnnotations</c> (XQuery).
/// </remarks>
public abstract class MapItem : MapOrArray
{
    /// <summary>The XPath version whose rules decide whether keys are the same (31 or 40).</summary>
    public int SpecVersion { get; protected set; } = 31;

    /// <summary>The value for a key.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or null if the map has no entry for the key.</returns>
    public abstract IGroundedValue? Get(AtomicValue key);

    /// <summary>The value for a string key.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or null if the map has no entry for the key.</returns>
    public virtual IGroundedValue? GetU(UnicodeString key) => Get(new StringValue(key));

    /// <summary>The number of entries.</summary>
    public abstract int Size { get; }

    /// <summary>Whether the map has no entries.</summary>
    public virtual bool IsEmpty => Size == 0;

    /// <summary>The keys.</summary>
    public virtual IAtomicIterator Keys() => new KeyIterator(KeyValuePairs().GetEnumerator());

    /// <summary>The entries.</summary>
    public abstract IEnumerable<KeyValuePair> KeyValuePairs();

    /// <summary>The entries after the one with a given key (empty if there is none).</summary>
    /// <param name="key">The key.</param>
    public IEnumerable<KeyValuePair> FollowingKeyValuePairs(AtomicValue key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        var matchKey = key.AsMapKey(SpecVersion);
        var found = false;
        foreach (var current in KeyValuePairs())
        {
            if (found)
            {
                yield return current;
            }
            else if (Equals(current.Key.AsMapKey(SpecVersion), matchKey))
            {
                found = true;
            }
        }
    }

    /// <summary>The entries before the one with a given key, nearest first.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The entries, or null if there is no entry for the key.</returns>
    public IEnumerable<KeyValuePair>? PrecedingKeyValuePairs(AtomicValue key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        if (Get(key) is null)
        {
            return null;
        }
        var matchKey = key.AsMapKey(SpecVersion);
        var preceding = new LinkedList<KeyValuePair>();
        foreach (var current in KeyValuePairs())
        {
            if (Equals(current.Key.AsMapKey(SpecVersion), matchKey))
            {
                break;
            }
            preceding.AddFirst(current);
        }
        return preceding;
    }

    /// <summary>The entries, each as a single-entry map.</summary>
    public ISequenceIterator Entries()
    {
        var entries = new List<IItem>();
        foreach (var entry in KeyValuePairs())
        {
            entries.Add(new SingleEntryMap(entry.Key, entry.Value, SpecVersion));
        }
        return new ListIterator<IItem>(entries);
    }

    /// <summary>A map with an entry added, or replaced if the key is already there.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public abstract MapItem Put(AtomicValue key, IGroundedValue value);

    /// <summary>A map without the entry for a key (the same map if there is none).</summary>
    /// <param name="key">The key.</param>
    public abstract MapItem Remove(AtomicValue key);

    /// <summary>Whether every key and value is an instance of the given types.</summary>
    /// <param name="keyType">The key type.</param>
    /// <param name="valueType">The value type.</param>
    public virtual bool Conforms(IPlainType keyType, SequenceType valueType)
    {
        if (keyType is null)
        {
            throw new ArgumentNullException(nameof(keyType));
        }
        if (valueType is null)
        {
            throw new ArgumentNullException(nameof(valueType));
        }
        foreach (var pair in KeyValuePairs())
        {
            if (!keyType.Matches(pair.Key) || !valueType.Matches(pair.Value))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>The most specific map type that the map is an instance of.</summary>
    /// <param name="th">The type hierarchy.</param>
    public virtual IItemType GetItemType(TypeHierarchy th)
    {
        if (IsEmpty)
        {
            return MapType.EmptyMapType;
        }
        IItemType commonKeyType = ErrorType.Instance;
        IItemType commonValueType = ErrorType.Instance;
        var minCardinality = int.MaxValue;
        var maxCardinality = 0;
        foreach (var pair in KeyValuePairs())
        {
            commonKeyType = CombinedItemType(th, commonKeyType, pair.Key.ItemType);
            maxCardinality = Math.Max(maxCardinality, pair.Value.Length);
            minCardinality = Math.Min(minCardinality, pair.Value.Length);
            var iter = pair.Value.Iterate();
            for (var item = iter.Next(); item is not null; item = iter.Next())
            {
                commonValueType = CombinedItemType(th, commonValueType, SaxonType.GetItemType(item, th));
            }
        }
        var valueType = maxCardinality == 0
            ? SequenceType.EmptySequence
            : SequenceType.MakeSequenceType(commonValueType, Cardinality.FromMinAndMax(minCardinality, maxCardinality));
        if (commonKeyType is not IPlainType)
        {
            commonKeyType = BuiltInAtomicType.AnyAtomic;
        }
        return new MapType((IPlainType)commonKeyType, valueType);
    }

    private static IItemType CombinedItemType(TypeHierarchy th, IItemType commonItemType, IItemType thisItemType) =>
        th.Relationship(commonItemType, thisItemType) switch
        {
            Affinity.SameType or Affinity.Subsumes => commonItemType,
            Affinity.SubsumedBy => thisItemType,
            _ => SaxonType.GetCommonSuperType(commonItemType, thisItemType, th),
        };

    /// <inheritdoc/>
    public override string ToShortString()
    {
        var sb = new StringBuilder();
        sb.Append('{');
        var count = Size;
        if (count == 0)
        {
            sb.Append('}');
        }
        else if (count <= 5)
        {
            var pos = 0;
            foreach (var pair in KeyValuePairs())
            {
                if (pos++ > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(Err.Depict(pair.Key)).Append(':').Append(Err.DepictSequence(pair.Value));
            }
            sb.Append('}');
        }
        else
        {
            var pos = 0;
            foreach (var pair in KeyValuePairs())
            {
                if (pos++ > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(Err.Depict(pair.Key));
                if (pos > 5)
                {
                    break;
                }
            }
            sb.Append("... (:size ").Append(count).Append(":)}");
        }
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override Genre Genre => Genre.Map;

    /// <inheritdoc/>
    public override bool IsArray => false;

    /// <inheritdoc/>
    public override bool IsMap => true;

    /// <inheritdoc/>
    public override IAtomicSequence Atomize() =>
        throw new XPathException("Cannot atomize a map (" + ToShortString() + ")", "FOTY0013");

    /// <summary>
    /// Whether every item of a value is known to be an instance of an item type (only an
    /// optimization: false means "not known").
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="itemType">The item type.</param>
    public static bool IsKnownToConform(ISequence value, IItemType itemType)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        // Problem is we don't have access to a TypeHierarchy object...
        if (ReferenceEquals(itemType, AnyItemType.Instance))
        {
            return true;
        }
        try
        {
            var iter = value.Iterate();
            for (var item = iter.Next(); item is not null; item = iter.Next())
            {
                if (item is AtomicValue av)
                {
                    if (itemType is not IAtomicType at || !SaxonType.IsSubType(av.ItemType, at))
                    {
                        return false;
                    }
                }
                else if (item is INodeInfo node)
                {
                    if (itemType is not INodeTest nt || !nt.Test(node))
                    {
                        return false;
                    }
                }
                else
                {
                    // functions, maps, arrays: give up (this is only an optimization)
                    return false;
                }
            }
            return true;
        }
        catch (XPathException)
        {
            return false;
        }
    }

    /// <summary>The item type of a value, if all its items are known to share the first item's type; otherwise <c>item()</c>.</summary>
    /// <param name="val">The value.</param>
    public static IItemType GetItemTypeOfSequence(ISequence val)
    {
        if (val is null)
        {
            throw new ArgumentNullException(nameof(val));
        }
        try
        {
            var first = val.Head();
            if (first is null)
            {
                return AnyItemType.Instance;
            }
            IItemType type = first switch
            {
                AtomicValue av => av.ItemType,
                INodeInfo node => Type.GNode.NodeKindType.MakeNodeKindTest(node.NodeKind),
                _ => AnyFunctionType.Instance,
            };
            return IsKnownToConform(val, type) ? type : AnyItemType.Instance;
        }
        catch (XPathException)
        {
            return AnyItemType.Instance;
        }
    }

    /// <inheritdoc/>
    public override OperandRole[] GetOperandRoles() => [OperandRole.SingleAtomic];

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => MapType.AnyMapType;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => null;

    /// <inheritdoc/>
    public override string Description => ToShortString();

    /// <inheritdoc/>
    public override int Arity => 1;

    /// <inheritdoc/>
    public override IXPathContext MakeNewContext(IXPathContext callingContext, IContextOriginator? originator) =>
        callingContext;

    /// <summary>Calls the map as a function: the value for the key, or the empty sequence.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The key.</param>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var key = (AtomicValue)arguments[0].Head()!;
        return (ISequence?)Get(key) ?? EmptySequence.Instance;
    }

    /// <summary>A map has no string value: FOTY0014.</summary>
    public override UnicodeString UnicodeStringValue =>
        throw new XPathException("A map has no string value", "FOTY0014");

    /// <inheritdoc/>
    public override IItem? ItemAt(int n) => n == 0 ? this : null;

    /// <summary>A map has no effective boolean value.</summary>
    public override bool EffectiveBooleanValue() =>
        throw new XPathException("A map item has no effective boolean value");

    /// <summary>The map as a string, for diagnostics.</summary>
    /// <param name="map">The map.</param>
    public static string MapToString(MapItem map)
    {
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }
        var buffer = new StringBuilder(256);
        buffer.Append('{');
        foreach (var pair in map.KeyValuePairs())
        {
            if (buffer.Length > 4)
            {
                buffer.Append(',');
            }
            buffer.Append(pair.Key).Append(':').Append(pair.Value);
        }
        buffer.Append('}');
        return buffer.ToString();
    }

    /// <inheritdoc/>
    public override bool IsTrustedResultType => true;

    /// <summary>
    /// Whether the other item is a map with the same keys, each with a deep-equal value; with
    /// the <c>map-order</c> option, the entries must also be in the same order.
    /// </summary>
    /// <param name="other">The other function item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="options">The settings of the comparison.</param>
    public override bool DeepEqual40(IFunctionItem other, IXPathContext context, Functions.DeepEqual.DeepEqualOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        if (other is MapItem otherMap && otherMap.Size == Size)
        {
            if (options.MapOrderSignificant)
            {
                var specVersion = SpecVersion;
                using var it1 = KeyValuePairs().GetEnumerator();
                using var it2 = otherMap.KeyValuePairs().GetEnumerator();
                while (it1.MoveNext() && it2.MoveNext())
                {
                    var kvp1 = it1.Current;
                    var kvp2 = it2.Current;
                    if (!Equals(kvp1.Key.AsMapKey(specVersion), kvp2.Key.AsMapKey(specVersion)))
                    {
                        return false;
                    }
                    if (!Functions.DeepEqual.DeepEqualSequences(kvp1.Value.Iterate(), kvp2.Value.Iterate(), context, options))
                    {
                        return false;
                    }
                }
                return true;
            }
            foreach (var kvp in KeyValuePairs())
            {
                var otherValue = otherMap.Get(kvp.Key);
                if (otherValue is null)
                {
                    return false;
                }
                if (!Functions.DeepEqual.DeepEqualSequences(otherValue.Iterate(), kvp.Value.Iterate(), context, options))
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }

    /// <summary>An iterator over the keys of a sequence of entries.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: MapItem.KeyIterator.")]
    public sealed class KeyIterator : IAtomicIterator
    {
        private readonly IEnumerator<KeyValuePair> _kvpIterator;

        /// <summary>Creates the iterator.</summary>
        /// <param name="kvpIterator">The entries.</param>
        public KeyIterator(IEnumerator<KeyValuePair> kvpIterator) =>
            _kvpIterator = kvpIterator ?? throw new ArgumentNullException(nameof(kvpIterator));

        /// <inheritdoc/>
        public AtomicValue? Next() => _kvpIterator.MoveNext() ? _kvpIterator.Current.Key : null;

        IItem? ISequenceIterator.Next() => Next();

        /// <inheritdoc/>
        public void Dispose() => _kvpIterator.Dispose();
    }

    /// <summary>The duplicates action of a map constructor: XQDY0137 for any duplicate key.</summary>
    /// <remarks>The Java tags it (<c>withTag</c>) for SEF export, which isn't ported.</remarks>
    public static readonly CallableFunction MapConstructorDuplicatesAction = new(
        (context, arguments) => throw new XPathException("Duplicate key in map constructor", "XQDY0137"),
        new SpecificFunctionType([], SequenceType.AnySequence));

    /// <summary>The duplicates action of <c>xsl:map</c>: XTDE3365 for any duplicate key.</summary>
    public static readonly CallableFunction XslMapDuplicatesAction = new(
        (context, arguments) => throw new XPathException("Duplicate key in xsl:map instruction", "XTDE3365"),
        new SpecificFunctionType([], SequenceType.AnySequence));

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("map");
        output.EmitAttribute("size", Size);
        foreach (var kvp in KeyValuePairs())
        {
            Literal.ExportAtomicValue(kvp.Key, output);
            Literal.ExportValue(kvp.Value, output);
        }
        output.EndElement();
    }
}
