// Ported from net/sf/saxon/functions/Idref.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The function <c>fn:idref()</c>: the elements and attributes of type IDREF or IDREFS that refer
/// to any of a sequence of IDs. It uses a built-in key over each document.
/// </summary>
internal class Idref : SystemFunction, IContextAccessorFunction
{
    /// <inheritdoc/>
    public bool DependsOnContext => Arity == 1;

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments)
    {
        var prop = StaticProperty.OrderedNodeset | StaticProperty.SingleDocumentNodeset | StaticProperty.NoNodesNewlyCreated;
        if (Arity == 1 || arguments![1].HasSpecialProperty(StaticProperty.ContextDocumentNodeset))
        {
            prop |= StaticProperty.ContextDocumentNodeset;
        }
        return prop;
    }

    /// <summary>The nodes of a document that refer to any of a sequence of IDs, in document order.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="keys">The IDs.</param>
    /// <param name="context">The dynamic context.</param>
    public static ISequenceIterator GetIdrefMultiple(ITreeInfo doc, ISequenceIterator keys, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var keyManager = context.Controller!.Executable!.TopLevelPackage!.KeyManager;
        var keySet = keyManager.GetKeyDefinitionSet(StandardNames.GetStructuredQName(StandardNames.XsIdrefs))!;
        var allValues = new MappingIterator(keys, item => keyManager.SelectByKey(keySet, doc, (StringValue)item, context));
        return new DocumentOrderIterator(allValues, LocalOrderComparer.Instance);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var start = arguments.Length == 1 ? GetContextNode(context) : (INodeInfo)arguments[1].Head()!;
        var arg2 = start.Root;
        if (arg2.NodeKind != SaxonType.Document)
        {
            throw new XPathException("In the idref() function," +
                                     " the tree being searched must be one whose root is a document node", "FODC0001", context);
        }
        return new LazySequence(GetIdrefMultiple(arg2.TreeInfo, arguments[0].Iterate(), context));
    }

    /// <summary>The one-argument form bound to the context node, as a function item.</summary>
    /// <param name="context">The dynamic context.</param>
    public IFunctionItem BindContext(IXPathContext context)
    {
        if (Arity == 2)
        {
            return this;
        }
        Func<IXPathContext, ISequence[], ISequence> body;
        try
        {
            var target = GetContextNode(context);
            body = (cxt, args) => Call(cxt, [args[0], target]);
        }
        catch (XPathException e)
        {
            // don't throw the error unless and until the function is called
            body = (cxt, args) => throw e;
        }
        return new CallableFunction(new SymbolicName.F(FunctionName, 1), body,
                                    new SpecificFunctionType(SequenceType.StringSequence, SequenceType.NodeSequence));
    }
}
