// Ported from net/sf/saxon/functions/UnparsedEntity.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>XSLT's <c>unparsed-entity-uri()</c> and <c>unparsed-entity-public-id()</c>.</summary>
internal abstract class UnparsedEntity : SystemFunction, IContextAccessorFunction
{
    /// <summary>The operation that gives the entity's system identifier (URI).</summary>
    public const int Uri = 0;

    /// <summary>The operation that gives the entity's public identifier.</summary>
    public const int PublicId = 1;

    private IItem? _boundContextItem;

    /// <summary>Whether the call reads the context item (the one-argument form).</summary>
    public bool DependsOnContext => Arity == 1;

    /// <summary>Which operation this is: <see cref="Uri"/> or <see cref="PublicId"/>.</summary>
    public abstract int Op { get; }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var operation = Op;
        var arg0 = arguments[0].Head()!.StringValue;
        INodeInfo? doc = null;
        if (Arity == 1)
        {
            var it = _boundContextItem ?? context.ContextItem;
            if (it is INodeInfo node)
            {
                doc = node.Root;
            }
            if (doc is null || doc.NodeKind != SaxonType.Document)
            {
                var code = operation == Uri ? "XTDE1370" : "XTDE1380";
                throw new XPathException("In function " + FunctionName.DisplayName +
                    ", the context item must be a node in a tree whose root is a document node", code, context);
            }
        }
        else
        {
            doc = (INodeInfo?)arguments[1].Head();
            doc = doc?.Root;
            if (doc is null || doc.NodeKind != SaxonType.Document)
            {
                var code = operation == Uri ? "XTDE1370" : "XTDE1380";
                throw new XPathException("In function " + FunctionName.DisplayName +
                    ", the second argument must be a document node", code, context);
            }
        }
        var ids = doc.TreeInfo.GetUnparsedEntity(arg0);
        var result = ids is null ? "" : ids[operation] ?? "";
        return operation == Uri ? new AnyUriValue(result) : new StringValue(result);
    }

    /// <summary>The function with the context item bound (as in the Java, this function itself, changed).</summary>
    /// <param name="context">The dynamic context.</param>
    public IFunctionItem BindContext(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        _boundContextItem = context.ContextItem;
        return this;
    }

    /// <summary><c>unparsed-entity-uri()</c>.</summary>
    public class UnparsedEntityUri : UnparsedEntity
    {
        /// <inheritdoc/>
        public override int Op => Uri;
    }

    /// <summary><c>unparsed-entity-public-id()</c>.</summary>
    public class UnparsedEntityPublicId : UnparsedEntity
    {
        /// <inheritdoc/>
        public override int Op => PublicId;
    }
}
