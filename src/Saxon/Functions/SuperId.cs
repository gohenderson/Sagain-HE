// Ported from net/sf/saxon/functions/SuperId.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Sort;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The functions <c>fn:id()</c> and <c>fn:element-with-id()</c>.</summary>
/// <remarks>Binding the context for a function item (Java <c>bindContext</c>) isn't ported.</remarks>
public abstract class SuperId : SystemFunction, IContextAccessorFunction
{
    /// <summary>Whether the function reads the context node (the one-argument form).</summary>
    public bool DependsOnContext => Arity == 1;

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
            // Test function-lookup-350. Don't throw the error unless and until the function is called.
            body = (cxt, args) => throw e;
        }
        return new CallableFunction(new SymbolicName.F(FunctionName, 1), body,
                                    new SpecificFunctionType(SequenceType.StringSequence, SequenceType.NodeSequence));
    }

    /// <summary>The operation of <c>fn:id()</c> (Java <c>ID</c>).</summary>
    public const int IdOp = 0;

    /// <summary>The operation of <c>fn:element-with-id()</c> (Java <c>ELEMENT_WITH_ID</c>).</summary>
    public const int ElementWithIdOp = 1;

    /// <summary>The operation: <see cref="IdOp"/> or <see cref="ElementWithIdOp"/>.</summary>
    public abstract int Op { get; }

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var prop = StaticProperty.OrderedNodeset |
                   StaticProperty.SingleDocumentNodeset |
                   StaticProperty.NoNodesNewlyCreated;
        if (Arity == 1 || (arguments[1].SpecialProperties & StaticProperty.ContextDocumentNodeset) != 0)
        {
            prop |= StaticProperty.ContextDocumentNodeset;
        }
        return prop;
    }

    /// <summary>The elements with the IDs in one string (separated by whitespace).</summary>
    /// <param name="doc">The document.</param>
    /// <param name="idrefs">The IDs.</param>
    /// <param name="operation">The operation.</param>
    public static ISequenceIterator GetIdSingle(ITreeInfo doc, UnicodeString idrefs, int operation)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        if (idrefs is null)
        {
            throw new ArgumentNullException(nameof(idrefs));
        }
        if (Whitespace.ContainsWhitespace(idrefs.CodePoints()))
        {
            var tokens = new IteratorWrapper(Whitespace.Tokens(idrefs).Cast<IItem>().GetEnumerator());
            var result = new MappingIterator(tokens, IdMappingFunction(doc, operation));
            return new DocumentOrderIterator(result, LocalOrderComparer.Instance);
        }
        return SingletonIterator.MakeIterator(doc.SelectId(idrefs.ToString(), operation == ElementWithIdOp));
    }

    /// <summary>The elements with the IDs in a sequence of strings (each separated by whitespace).</summary>
    /// <param name="doc">The document.</param>
    /// <param name="idrefs">The strings.</param>
    /// <param name="operation">The operation.</param>
    public static ISequenceIterator GetIdMultiple(ITreeInfo doc, ISequenceIterator idrefs, int operation)
    {
        var result = new MappingIterator(idrefs, IdMappingFunction(doc, operation));
        return new DocumentOrderIterator(result, LocalOrderComparer.Instance);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var start = arguments.Length == 1 ? GetContextNode(context) : (INodeInfo)arguments[1].Head()!;
        var arg1 = start.Root;
        if (arg1.NodeKind != SaxonType.Document)
        {
            throw new XPathException("In the " + FunctionName.LocalPart + "() function," +
                                     " the tree being searched must be one whose root is a document node", "FODC0001", context);
        }
        var doc = arg1.TreeInfo;
        ISequenceIterator result;
        if (arguments[0] is AtomicValue av)
        {
            result = GetIdSingle(doc, av.UnicodeStringValue, Op);
        }
        else
        {
            result = GetIdMultiple(doc, arguments[0].Iterate(), Op);
        }
        return SequenceTool.ToLazySequence(result);
    }

    // Java's IdMappingFunction class.
    private static MappingFunction IdMappingFunction(ITreeInfo document, int operation) => item =>
    {
        var idrefs = Whitespace.Trim(item.UnicodeStringValue);
        if (Whitespace.ContainsWhitespace(idrefs.CodePoints()))
        {
            var tokens = new IteratorWrapper(Whitespace.Tokens(idrefs).Cast<IItem>().GetEnumerator());
            return new MappingIterator(tokens, IdMappingFunction(document, operation));
        }
        return SingletonIterator.MakeIterator(document.SelectId(idrefs.ToString(), operation == ElementWithIdOp));
    };

    /// <summary>The function <c>fn:id()</c>.</summary>
    public class Id : SuperId
    {
        /// <inheritdoc/>
        public override int Op => IdOp;
    }

    /// <summary>The function <c>fn:element-with-id()</c>.</summary>
    public class ElementWithId : SuperId
    {
        /// <inheritdoc/>
        public override int Op => ElementWithIdOp;
    }
}
