// Ported from net/sf/saxon/functions/KeyFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Expr.Sort;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Tree.Util;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The XSLT function <c>key()</c>: the nodes with a value of a key declared by <c>xsl:key</c>.</summary>
/// <remarks>
/// In the Java, <c>getOrigin</c> turns XPDY0002 into XTDE1270 when the third argument "is a
/// <c>RootExpression</c>"; the argument is a value, never an expression, so that branch never runs
/// and isn't ported. The Java also makes, and drops, a filtered sequence for a single sought value
/// when the origin isn't the document node; it then finds the same nodes by the general route,
/// as this port does directly.
/// </remarks>
public class KeyFn : SystemFunction, IStatefulSystemFunction
{
    private KeyDefinitionSet? _staticKeySet;

    /// <summary>The key manager of the package the call is in.</summary>
    public KeyManager KeyManager => RetainedStaticContext.PackageData.KeyManager;

    /// <summary>The namespaces for the key's name.</summary>
    public INamespaceResolver NamespaceResolver => RetainedStaticContext;

    /// <summary>Makes a call on <c>key()</c> for a key the optimizer has made.</summary>
    /// <param name="keyManager">The key manager.</param>
    /// <param name="keySet">The key.</param>
    /// <param name="name">The key's name.</param>
    /// <param name="value">The sought value.</param>
    /// <param name="doc">The document to search.</param>
    /// <param name="rsc">The static context.</param>
    public static Expression InternalKeyCall(KeyManager keyManager, KeyDefinitionSet keySet, string name,
                                             Expression value, Expression doc, RetainedStaticContext rsc)
    {
        var fn = (KeyFn)MakeFunction("key", rsc, 3);
        fn._staticKeySet = keySet;
        try
        {
            fn.FixArguments(new StringLiteral(name), value, doc);
        }
        catch (XPathException)
        {
            // shouldn't happen
        }
        return fn.MakeFunctionCall(new StringLiteral(name), value, doc);
    }

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments)
    {
        var prop = StaticProperty.OrderedNodeset | StaticProperty.SingleDocumentNodeset | StaticProperty.NoNodesNewlyCreated;
        if (Arity == 2 || (arguments![2].SpecialProperties & StaticProperty.ContextDocumentNodeset) != 0)
        {
            prop |= StaticProperty.ContextDocumentNodeset;
        }
        return prop;
    }

    /// <inheritdoc/>
    public SystemFunction Copy()
    {
        var k2 = (KeyFn)MakeFunction(FunctionName.LocalPart, RetainedStaticContext, Arity);
        k2._staticKeySet = _staticKeySet;
        return k2;
    }

    /// <inheritdoc/>
    /// <remarks>Finds the key now if its name is a literal; gives null.</remarks>
    /// <exception cref="XPathException">XTDE1260: the key isn't known.</exception>
    public override Expression? FixArguments(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0] is StringLiteral literal && _staticKeySet is null)
        {
            _staticKeySet = GetKeyDefinitionSet(KeyManager, literal.Stringify());
        }
        return null;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var origin = arguments.Length == 3 ? (INodeInfo)GetOrigin(context, arguments[2]) : GetContextRoot(context);
        if (origin.Root.NodeKind != SaxonType.Document)
        {
            throw new XPathException("In the key() function," +
                                     " the node supplied in the third argument (or the context node if absent)" +
                                     " must be in a tree whose root is a document node", "XTDE1270", context);
        }
        var keyManager = KeyManager;
        var selectedKeySet = _staticKeySet ?? GetKeyDefinitionSet(keyManager, arguments[0].Head()!.StringValue);
        return Search(keyManager, context, arguments[1], origin, selectedKeySet);
    }

    private static INodeInfo GetContextRoot(IXPathContext context)
    {
        var contextItem = context.ContextItem;
        if (contextItem is null)
        {
            throw new XPathException("Cannot call the key() function when there is no context item", "XTDE1270", context);
        }
        if (contextItem is not INodeInfo node)
        {
            throw new XPathException("Cannot call the key() function when the context item is not a node", "XTDE1270", context);
        }
        return node.Root;
    }

    private static IItem GetOrigin(IXPathContext context, ISequence argument2)
    {
        try
        {
            return argument2.Head()!;
        }
        catch (XPathException e)
        {
            if (e.HasErrorCode("XPDY0050"))
            {
                throw new XPathException("In the key() function," +
                                         " the node supplied in the third argument (or the context node if absent)" +
                                         " must be in a tree whose root is a document node", "XTDE1270", context);
            }
            if (e.HasErrorCode("XPTY0020", "XPTY0019"))
            {
                throw new XPathException("Cannot call the key() function when the context item is an atomic value",
                                         "XTDE1270", context);
            }
            throw;
        }
    }

    private KeyDefinitionSet GetKeyDefinitionSet(KeyManager keyManager, string keyName)
    {
        StructuredQName qName;
        try
        {
            qName = StructuredQName.FromLexicalQName(keyName, false, StructuredQName.Qupl, NamespaceResolver);
        }
        catch (XPathException err)
        {
            throw new XPathException("Invalid key name: " + err.Message, "XTDE1260");
        }
        return keyManager.GetKeyDefinitionSet(qName)
               ?? throw new XPathException("Key '" + keyName + "' has not been defined", "XTDE1260");
    }

    /// <summary>The nodes of a key with any of a sequence of values, within a subtree.</summary>
    /// <param name="keyManager">The key manager.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="sought">The sought values.</param>
    /// <param name="origin">The root of the subtree.</param>
    /// <param name="selectedKeySet">The key.</param>
    protected static ISequence Search(KeyManager keyManager, IXPathContext context, ISequence sought,
                                      INodeInfo origin, KeyDefinitionSet selectedKeySet)
    {
        if (keyManager is null)
        {
            throw new ArgumentNullException(nameof(keyManager));
        }
        if (sought is null)
        {
            throw new ArgumentNullException(nameof(sought));
        }
        if (origin is null)
        {
            throw new ArgumentNullException(nameof(origin));
        }
        if (selectedKeySet is null)
        {
            throw new ArgumentNullException(nameof(selectedKeySet));
        }
        var doc = origin.Root;
        bool InSubtree(IItem item) => Navigator.IsAncestorOrSelf(origin, (INodeInfo)item);
        if (selectedKeySet.IsComposite)
        {
            var soughtKey = sought.Iterate();
            var all = keyManager.SelectByCompositeKey(selectedKeySet, doc.TreeInfo, soughtKey, context);
            return origin.Equals(doc) ? new LazySequence(all) : new LazySequence(ItemMappingIterator.Filter(all, InSubtree));
        }
        if (sought is AtomicValue av)
        {
            var results = keyManager.SelectByKey(selectedKeySet, doc.TreeInfo, av, context);
            if (results is EmptyIterator)
            {
                return EmptySequence.Instance;
            }
            if (results is SingletonIterator)
            {
                var result = (INodeInfo)results.Next()!;
                return doc.Equals(origin) || Navigator.IsAncestorOrSelf(origin, result) ? result : EmptySequence.Instance;
            }
            if (doc.Equals(origin))
            {
                return new LazySequence(results);
            }
        }
        var keys = sought.Iterate();
        AtomicValue? keyValue;
        var allKeyIterators = new List<ISequenceIterator>();
        while ((keyValue = (AtomicValue?)keys.Next()) is not null)
        {
            allKeyIterators.Add(keyManager.SelectByKey(selectedKeySet, doc.TreeInfo, keyValue, context));
        }
        ISequenceIterator allResults;
        if (allKeyIterators.Count == 0)
        {
            return EmptySequence.Instance;
        }
        allResults = allKeyIterators.Count == 1
            ? allKeyIterators[0]
            : new UnionIterator(allKeyIterators, LocalOrderComparer.Instance);
        return origin.Equals(doc)
            ? new LazySequence(allResults)
            : new LazySequence(ItemMappingIterator.Filter(allResults, InSubtree));
    }
}
