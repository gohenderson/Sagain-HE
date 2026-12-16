// Ported from net/sf/saxon/trans/KeyIndex.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Trans;

/// <summary>
/// The index for one key over one document: a map from the key values (as match keys) to the
/// nodes that have them, in document order.
/// </summary>
/// <remarks>
/// An entry holds a single node or a list of them, as in the Java. Range keys aren't supported on
/// .NET (as in SaxonCS), so the map is always a hash map.
/// </remarks>
internal class KeyIndex
{
    /// <summary>The state of an index (Java <c>Status</c>, the name of the property here).</summary>
    public enum IndexStatus
    {
        /// <summary>Being built.</summary>
        UnderConstruction,

        /// <summary>Built and ready.</summary>
        Built,

        /// <summary>Building it failed.</summary>
        Failed,
    }

    private readonly Dictionary<IAtomicMatchKey, object> _index = new(100);
    private UType _keyTypesPresent = UType.Void;
    private UType _keyTypesConvertedFromUntyped = UType.StringLike;
    private HashSet<UnicodeString>? _untypedKeys;
    private ConversionRules? _rules;
    private int _implicitTimezone;
    private IStringCollator? _collation;
    private readonly int _creatingThread;

    /// <summary>Creates an empty index.</summary>
    /// <param name="isRangeKey">Whether it's for a range key (not supported on .NET).</param>
    public KeyIndex(bool isRangeKey)
    {
        if (isRangeKey)
        {
            throw new NotSupportedException("saxon:range-key is not supported on .NET");
        }
        _creatingThread = Environment.CurrentManagedThreadId;
        Status = IndexStatus.UnderConstruction;
    }

    /// <summary>The underlying map.</summary>
    public IReadOnlyDictionary<IAtomicMatchKey, object> UnderlyingMap => _index;

    /// <summary>Whether the index was created by the current thread.</summary>
    public bool IsCreatedInThisThread => _creatingThread == Environment.CurrentManagedThreadId;

    /// <summary>The index's state.</summary>
    public IndexStatus Status { get; set; }

    /// <summary>Builds the index for every definition of a key over a document.</summary>
    /// <param name="keySet">The key's definitions.</param>
    /// <param name="doc">The document.</param>
    /// <param name="context">The dynamic context.</param>
    public void BuildIndex(KeyDefinitionSet keySet, ITreeInfo doc, IXPathContext context)
    {
        if (keySet is null)
        {
            throw new ArgumentNullException(nameof(keySet));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var definitions = keySet.KeyDefinitions;
        for (var k = 0; k < definitions.Count; k++)
        {
            ConstructIndex(doc, definitions[k], context, k == 0);
        }
        _rules = context.Configuration.ConversionRules;
        _implicitTimezone = context.ImplicitTimezone;
        _collation = definitions[0].Collation;
    }

    // Adds the entries for one key definition
    private void ConstructIndex(ITreeInfo doc, KeyDefinition keydef, IXPathContext context, bool isFirst)
    {
        var match = keydef.Match;
        var xc = context.NewContext();
        xc.Origin = keydef;
        xc.SetCurrentComponent(keydef.DeclaringComponent);
        xc.TemporaryOutputState = StandardNames.XslKey;
        var map = keydef.StackFrameMap;
        if (map is not null)
        {
            xc.OpenStackFrame(map);
        }
        SequenceTool.Supply(match.SelectNodes(doc, xc), node => ProcessNode((INodeInfo)node, keydef, xc, isFirst));
    }

    // Adds the entries for one node
    private void ProcessNode(INodeInfo node, KeyDefinition keydef, XPathContextMajor xc, bool isFirst)
    {
        var si = new ManualIterator(node);
        xc.CurrentIterator = si;
        var collation = keydef.Collation;
        var implicitTimezone = xc.ImplicitTimezone;
        var use = keydef.ObtainUseEvaluator();
        var useval = use(xc);
        if (keydef.IsComposite)
        {
            var amks = new List<IAtomicMatchKey>(4);
            SequenceTool.Supply(useval, keyVal => amks.Add(GetCollationKey((AtomicValue)keyVal, collation, implicitTimezone)));
            AddEntry(new CompositeAtomicMatchKey(amks), node, isFirst);
        }
        else
        {
            AtomicValue? keyVal;
            while ((keyVal = (AtomicValue?)useval.Next()) is not null)
            {
                if (keyVal.IsNaN)
                {
                    // ignore NaN values: they never match anything
                    continue;
                }
                var actualUType = keyVal.UType;
                if (!_keyTypesPresent.Subsumes(actualUType))
                {
                    _keyTypesPresent = _keyTypesPresent.Union(actualUType);
                }
                var amk = GetCollationKey(keyVal, collation, implicitTimezone);
                if (actualUType.Equals(UType.UntypedAtomic) && keydef.IsConvertUntypedToOther)
                {
                    _untypedKeys ??= new HashSet<UnicodeString>();
                    _untypedKeys.Add(keyVal.UnicodeStringValue);
                }
                AddEntry(amk, node, isFirst);
            }
        }
    }

    // Adds a node to the entry for a value, keeping the entry in document order
    private void AddEntry(IAtomicMatchKey val, INodeInfo curr, bool isFirst)
    {
        if (!_index.TryGetValue(val, out var value))
        {
            _index[val] = curr;
            return;
        }
        List<INodeInfo> nodes;
        if (value is INodeInfo single)
        {
            nodes = new List<INodeInfo>(4) { single };
            _index[val] = nodes;
        }
        else
        {
            nodes = (List<INodeInfo>)value;
        }
        if (isFirst)
        {
            // the nodes are coming in document order, so the new one goes at the end, unless it's
            // the same node with a second key value
            if (!ReferenceEquals(nodes[nodes.Count - 1], curr))
            {
                nodes.Add(curr);
            }
        }
        else
        {
            // a later key definition: insert the node in document order, unless it's already there
            var comparer = LocalOrderComparer.Instance;
            var found = false;
            for (var i = nodes.Count - 1; i >= 0; i--)
            {
                var d = comparer.Compare(curr, nodes[i]);
                if (d >= 0)
                {
                    if (d != 0)
                    {
                        nodes.Insert(i + 1, curr);
                    }
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                nodes.Insert(0, curr);
            }
        }
    }

    /// <summary>
    /// Adds entries for the untyped values converted to a type, so that values of that type find
    /// them.
    /// </summary>
    /// <param name="type">The type.</param>
    public void ReindexUntypedValues(BuiltInAtomicType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        var uType = type.UType;
        if (UType.StringLike.Subsumes(uType))
        {
            return;
        }
        if (UType.Numeric.Subsumes(uType))
        {
            type = BuiltInAtomicType.Double;
        }
        var converter = type.GetStringConverter(_rules!);
        foreach (var v in _untypedKeys!)
        {
            var uk = GetCollationKey(new StringValue(v), _collation, _implicitTimezone);
            var convertedValue = converter.ConvertString(v).AsAtomic();
            var amk = GetCollationKey(convertedValue, _collation, _implicitTimezone);
            var value = _index[uk];
            if (value is INodeInfo node)
            {
                AddEntry(amk, node, false);
            }
            else
            {
                foreach (var n in (List<INodeInfo>)value)
                {
                    AddEntry(amk, n, false);
                }
            }
        }
    }

    /// <summary>Whether the index is empty.</summary>
    public bool IsEmpty => _index.Count == 0;

    /// <summary>The nodes with a key value, in document order.</summary>
    /// <param name="soughtValue">The value.</param>
    public ISequenceIterator GetNodes(AtomicValue soughtValue)
    {
        if (soughtValue is null)
        {
            throw new ArgumentNullException(nameof(soughtValue));
        }
        if (_untypedKeys is not null && !_keyTypesConvertedFromUntyped.Subsumes(soughtValue.UType))
        {
            ReindexUntypedValues(soughtValue.PrimitiveType);
            _keyTypesConvertedFromUntyped = _keyTypesConvertedFromUntyped.Union(soughtValue.PrimitiveType.UType);
        }
        if (soughtValue.IsUntypedAtomic)
        {
            // an untyped value matches keys of every type it can be converted to
            var resultNodes = new List<INodeInfo>();
            var counter = 0;
            foreach (var type in _keyTypesPresent.Decompose())
            {
                var targetType = (IAtomicType)UType.ToItemType(type);
                var converted = Converter.Convert(soughtValue, targetType, _rules!);
                if (_index.TryGetValue(GetCollationKey(converted, _collation, _implicitTimezone), out var value))
                {
                    counter++;
                    if (value is INodeInfo node)
                    {
                        resultNodes.Add(node);
                    }
                    else
                    {
                        resultNodes.AddRange((List<INodeInfo>)value);
                    }
                }
            }
            ISequenceIterator result = new ListIterator<INodeInfo>(resultNodes);
            if (counter > 1)
            {
                result = new DocumentOrderIterator(result, GlobalOrderComparer.Instance);
            }
            return result;
        }
        _index.TryGetValue(GetCollationKey(soughtValue, _collation, _implicitTimezone), out var found);
        return EntryIterator(found);
    }

    // The nodes of an entry (a node, a list, or none)
    private static ISequenceIterator EntryIterator(object? value) => value switch
    {
        null => EmptyIterator.Instance,
        INodeInfo node => SingletonIterator.MakeIterator(node),
        _ => new ListIterator<INodeInfo>((List<INodeInfo>)value),
    };

    /// <summary>The nodes with a composite key value.</summary>
    /// <param name="soughtValue">The values making up the key.</param>
    public ISequenceIterator GetComposite(ISequenceIterator soughtValue)
    {
        var amks = new List<IAtomicMatchKey>(4);
        SequenceTool.Supply(soughtValue, keyVal => amks.Add(GetCollationKey((AtomicValue)keyVal, _collation, _implicitTimezone)));
        _index.TryGetValue(new CompositeAtomicMatchKey(amks), out var value);
        return EntryIterator(value);
    }

    // The match key for a value: strings use the collation
    private static IAtomicMatchKey GetCollationKey(AtomicValue value, IStringCollator? collation, int implicitTimezone)
    {
        if (UType.StringLike.Subsumes(value.UType))
        {
            return collation is null
                ? value.UnicodeStringValue.Tidy()
                : collation.GetCollationKey(value.UnicodeStringValue);
        }
        return value.GetXPathMatchKey(collation!, implicitTimezone, 31)!;
    }

    // The match key of a composite key: the match keys of its values
    private sealed class CompositeAtomicMatchKey : IAtomicMatchKey
    {
        private readonly List<IAtomicMatchKey> _keys;

        public CompositeAtomicMatchKey(List<IAtomicMatchKey> keys) => _keys = keys;

        public AtomicValue AsAtomic() => throw new NotSupportedException();

        public override bool Equals(object? obj)
        {
            if (obj is CompositeAtomicMatchKey other && other._keys.Count == _keys.Count)
            {
                for (var i = 0; i < _keys.Count; i++)
                {
                    if (!_keys[i].Equals(other._keys[i]))
                    {
                        return false;
                    }
                }
                return true;
            }
            return false;
        }

        public override int GetHashCode()
        {
            var h = 0x1ab27cd6;
            foreach (var amk in _keys)
            {
                h ^= amk.GetHashCode();
                h <<= 1;
            }
            return h;
        }
    }
}
