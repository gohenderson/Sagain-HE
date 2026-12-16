// Ported from net/sf/saxon/trans/KeyManager.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Runtime.CompilerServices;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Sxpath;
using Sagain.Trace;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Trans;

/// <summary>
/// The keys of a package (the <c>xsl:key</c> declarations, and the built-in key that
/// <c>fn:idref()</c> uses), and the indexes built for them.
/// </summary>
/// <remarks>
/// <para>An index a key can share across transformations is held against its document in a
/// <see cref="ConditionalWeakTable{TKey, TValue}"/>, which keeps it as long as the document
/// lives. The Java holds it in a weak hash map and keeps it alive with the document's (or the
/// document pool's) user data, to the same effect. An index that can't be shared (the key uses
/// global variables or other components) is held by the <see cref="Controller"/>.</para>
/// </remarks>
internal class KeyManager
{
    private readonly PackageData _packageData;
    private readonly Dictionary<StructuredQName, KeyDefinitionSet> _keyDefinitions = new(10);
    private readonly ConditionalWeakTable<ITreeInfo, Dictionary<int, KeyIndex>> _docIndexes = new();
    private readonly object _lock = new();

    /// <summary>Creates the key manager, with the built-in key for <c>fn:idref()</c>.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="pack">The package.</param>
    public KeyManager(Configuration config, PackageData pack)
    {
        _packageData = pack;
        RegisterIdrefKey(config ?? throw new ArgumentNullException(nameof(config)));
    }

    // The key behind fn:idref(): it indexes each element or attribute of type IDREF or IDREFS
    // by each token of its string value
    private void RegisterIdrefKey(Configuration config)
    {
        var qName = StandardNames.GetStructuredQName(StandardNames.XsIdrefs);
        if (!_keyDefinitions.ContainsKey(qName))
        {
            var pp = new BasePatternWithPredicate(
                new ItemTypePattern(ChoiceItemType.Of(NodeKindType.Element, NodeKindType.Attribute)),
                new IsIdRef());
            var sc = new IndependentContext(config, _packageData.HostLanguageVersion == 40 ? 40 : 31)
            {
                PackageData = _packageData,
            };
            var rsc = new RetainedStaticContext(sc);
            var sf = SystemFunction.MakeCall("string", rsc, new ContextItemExpression());
            var use = SystemFunction.MakeCall("tokenize", rsc, sf); // Use the new tokenize#1
            var symbolicName = new SymbolicName(StandardNames.XslKey, qName);
            var key = new KeyDefinition(symbolicName, pp, use, null, null)
            {
                PackageData = _packageData,
                IndexedItemType = BuiltInAtomicType.String,
            };
            AddKeyDefinition(qName, key, true, config);
        }
    }

    /// <summary>Registers a key's name, before its definitions are compiled.</summary>
    /// <param name="keyName">The key's name.</param>
    public void PreRegisterKeyDefinition(StructuredQName keyName)
    {
        lock (_lock)
        {
            if (!_keyDefinitions.ContainsKey(keyName))
            {
                _keyDefinitions[keyName] = new KeyDefinitionSet(keyName, _keyDefinitions.Count);
            }
        }
    }

    /// <summary>Adds a key definition.</summary>
    /// <param name="keyName">The key's name.</param>
    /// <param name="keydef">The definition.</param>
    /// <param name="reusable">Whether indexes built for it can be shared across transformations.</param>
    /// <param name="config">The configuration.</param>
    /// <exception cref="XPathException">The definition conflicts with others of the same name.</exception>
    public void AddKeyDefinition(StructuredQName keyName, KeyDefinition keydef, bool reusable, Configuration config)
    {
        lock (_lock)
        {
            if (!_keyDefinitions.TryGetValue(keyName, out var keySet))
            {
                keySet = new KeyDefinitionSet(keyName, _keyDefinitions.Count);
                _keyDefinitions[keyName] = keySet;
            }
            keySet.AddKeyDefinition(keydef);
            if (!reusable)
            {
                keySet.IsReusable = false;
            }
            if (keySet.IsBackwardsCompatible)
            {
                // in compatibility mode, every definition of the key indexes strings
                foreach (var kd in keySet.KeyDefinitions)
                {
                    kd.IsBackwardsCompatible = true;
                    if (!kd.Body!.ItemType.Equals(BuiltInAtomicType.String))
                    {
                        var exp = new AtomicSequenceConverter(kd.Body, BuiltInAtomicType.String);
                        exp.AllocateConverterStatically(config, false);
                        kd.Body = exp;
                    }
                }
            }
        }
    }

    /// <summary>The definitions of a key, or null if there are none.</summary>
    /// <param name="qName">The key's name.</param>
    public KeyDefinitionSet? GetKeyDefinitionSet(StructuredQName qName) =>
        _keyDefinitions.TryGetValue(qName, out var set) ? set : null;

    /// <summary>
    /// A key with a single definition that has the given match pattern, use expression and
    /// collation, or null.
    /// </summary>
    /// <param name="finder">The match pattern.</param>
    /// <param name="use">The use expression.</param>
    /// <param name="collationName">The collation's URI.</param>
    public KeyDefinitionSet? FindKeyDefinition(MatchPattern finder, Expression use, string? collationName)
    {
        foreach (var keySet in _keyDefinitions.Values)
        {
            if (keySet.KeyDefinitions.Count == 1)
            {
                foreach (var keyDef in keySet.KeyDefinitions)
                {
                    if (keyDef.Match.IsEqual(finder) && keyDef.Use.IsEqual(use) &&
                        keyDef.CollationName == collationName)
                    {
                        return keySet;
                    }
                }
            }
        }
        return null;
    }

    /// <summary>The nodes of a document with a key value.</summary>
    /// <param name="keySet">The key.</param>
    /// <param name="doc">The document.</param>
    /// <param name="soughtValue">The value, or null (which finds nothing).</param>
    /// <param name="context">The dynamic context.</param>
    public ISequenceIterator SelectByKey(KeyDefinitionSet keySet, ITreeInfo doc, AtomicValue? soughtValue, IXPathContext context)
    {
        if (keySet is null)
        {
            throw new ArgumentNullException(nameof(keySet));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (soughtValue is null)
        {
            return EmptyIterator.Instance;
        }
        if (keySet.IsBackwardsCompatible)
        {
            // in compatibility mode, keys are compared as strings
            var rules = context.Configuration.ConversionRules;
            soughtValue = Converter.Convert(soughtValue, BuiltInAtomicType.String, rules);
        }
        else
        {
            // numbers are indexed as doubles
            var itemType = soughtValue.PrimitiveType;
            if (itemType.Equals(BuiltInAtomicType.Integer) ||
                itemType.Equals(BuiltInAtomicType.Decimal) ||
                itemType.Equals(BuiltInAtomicType.Float))
            {
                soughtValue = new DoubleValue(((NumericValue)soughtValue).ToDouble());
            }
        }
        var index = ObtainIndex(keySet, doc, context);
        return index.GetNodes(soughtValue);
    }

    /// <summary>The nodes of a document with a composite key value.</summary>
    /// <param name="keySet">The key.</param>
    /// <param name="doc">The document.</param>
    /// <param name="soughtValue">The values making up the key value.</param>
    /// <param name="context">The dynamic context.</param>
    public ISequenceIterator SelectByCompositeKey(KeyDefinitionSet keySet, ITreeInfo doc, ISequenceIterator soughtValue, IXPathContext context) =>
        ObtainIndex(keySet, doc, context).GetComposite(soughtValue);

    /// <summary>The index of a key over a document, built if it hasn't been.</summary>
    /// <param name="keySet">The key.</param>
    /// <param name="doc">The document.</param>
    /// <param name="context">The dynamic context.</param>
    public KeyIndex ObtainIndex(KeyDefinitionSet keySet, ITreeInfo doc, IXPathContext context)
    {
        if (keySet is null)
        {
            throw new ArgumentNullException(nameof(keySet));
        }
        return keySet.IsReusable
            ? ObtainIndex(keySet, doc, context, shared: true)
            : ObtainIndex(keySet, doc, context, shared: false);
    }

    // Java obtainSharedIndex and obtainLocalIndex, which differ only in where the index is kept
    private KeyIndex ObtainIndex(KeyDefinitionSet keySet, ITreeInfo doc, IXPathContext context, bool shared)
    {
        var keySetNumber = keySet.KeySetNumber;
        var index = shared ? GetSharedIndex(doc, keySetNumber) : GetLocalIndex(doc, keySetNumber, context);
        if (index is not null)
        {
            var status = index.Status;
            if (status == KeyIndex.IndexStatus.UnderConstruction)
            {
                if (index.IsCreatedInThisThread)
                {
                    // the key definition is recursive
                    throw new XPathException("Key definition " + keySet.KeyName.DisplayName + " is circular")
                        .WithXPathContext(context)
                        .WithErrorCode("XTDE0640");
                }
                // another thread is building it: build our own
                index = null;
            }
            else if (status == KeyIndex.IndexStatus.Failed)
            {
                throw new XPathException("Construction of index for key " + keySet.KeyName.DisplayName + " was unsuccessful");
            }
        }
        if (index is null)
        {
            index = new KeyIndex(keySet.IsRangeKey);
            lock (_lock)
            {
                index.Status = KeyIndex.IndexStatus.UnderConstruction;
                var index2 = shared ? PutSharedIndex(doc, keySetNumber, index) : PutLocalIndex(doc, keySetNumber, index, context);
                if (index2.Status == KeyIndex.IndexStatus.Built)
                {
                    return index2;
                }
                index = index2;
            }
            index.BuildIndex(keySet, doc, context);
            lock (_lock)
            {
                index.Status = KeyIndex.IndexStatus.Built;
                index = shared ? PutSharedIndex(doc, keySetNumber, index) : PutLocalIndex(doc, keySetNumber, index, context);
            }
        }
        return index;
    }

    // Keeps an index for a document, unless a built one is there already; returns the one kept
    private KeyIndex PutSharedIndex(ITreeInfo doc, int keyFingerprint, KeyIndex index)
    {
        lock (_lock)
        {
            var indexList = _docIndexes.GetValue(doc, _ => new Dictionary<int, KeyIndex>(10));
            if (!indexList.TryGetValue(keyFingerprint, out var result) || result.Status != KeyIndex.IndexStatus.Built)
            {
                indexList[keyFingerprint] = index;
                result = index;
            }
            return result;
        }
    }

    private KeyIndex PutLocalIndex(ITreeInfo doc, int keyFingerprint, KeyIndex index, IXPathContext context)
    {
        lock (_lock)
        {
            var masterIndex = context.Controller!.LocalIndexes;
            if (!masterIndex.TryGetValue(keyFingerprint, out var docIndexes))
            {
                docIndexes = new Dictionary<long, KeyIndex>();
                masterIndex[keyFingerprint] = docIndexes;
            }
            if (!docIndexes.TryGetValue(doc.DocumentNumber, out var result) || result.Status != KeyIndex.IndexStatus.Built)
            {
                docIndexes[doc.DocumentNumber] = index;
                result = index;
            }
            return result;
        }
    }

    private KeyIndex? GetSharedIndex(ITreeInfo doc, int keyFingerprint)
    {
        lock (_lock)
        {
            return _docIndexes.TryGetValue(doc, out var indexList) && indexList.TryGetValue(keyFingerprint, out var index)
                ? index
                : null;
        }
    }

    private KeyIndex? GetLocalIndex(ITreeInfo doc, int keyFingerprint, IXPathContext context)
    {
        lock (_lock)
        {
            var masterIndex = context.Controller!.LocalIndexes;
            return masterIndex.TryGetValue(keyFingerprint, out var docIndexes) &&
                   docIndexes.TryGetValue(doc.DocumentNumber, out var index)
                ? index
                : null;
        }
    }

    /// <summary>Discards the shared indexes built for a document.</summary>
    /// <param name="doc">The document.</param>
    public void ClearDocumentIndexes(ITreeInfo doc)
    {
        lock (_lock)
        {
            _docIndexes.Remove(doc);
        }
    }

    /// <summary>Every key.</summary>
    public ICollection<KeyDefinitionSet> AllKeyDefinitionSets => _keyDefinitions.Values;

    /// <summary>The number of keys (including the built-in one for <c>fn:idref()</c>).</summary>
    public int NumberOfKeyDefinitions => _keyDefinitions.Count;

    /// <summary>Writes the key definitions (except the one <c>fn:idref</c> uses) to an expression
    /// presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <param name="componentIdMap">The component numbers, when exporting a package; otherwise null.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void ExportKeys(ExpressionPresenter output, IDictionary<Component, int>? componentIdMap)
    {
        foreach (var e in _keyDefinitions)
        {
            var reusable = e.Value.IsReusable;
            foreach (var kd in e.Value.KeyDefinitions)
            {
                if (!kd.ObjectName.Equals(StandardNames.GetStructuredQName(StandardNames.XsIdrefs)))
                {
                    kd.Export(output, reusable, componentIdMap);
                }
            }
        }
    }
}
