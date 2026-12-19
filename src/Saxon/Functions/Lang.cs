// Ported from net/sf/saxon/functions/Lang.java (Saxon-HE 13.1).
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

/// <summary>The function <c>fn:lang()</c>, with one or two arguments.</summary>
/// <remarks>
/// Binding the context for a function item (Java <c>bindContext</c>) isn't ported, nor is
/// XPath 4.0's <c>Parcel</c> as a context item.
/// </remarks>
internal class Lang : SystemFunction, IContextAccessorFunction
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
            var target = GetAndCheckContextItem(context);
            body = (cxt, args) => BooleanValue.Get(IsLang(args[0].Head()!.StringValue, target));
        }
        catch (XPathException e)
        {
            // Test function-lookup-275. Don't throw the error unless and until the function is called.
            body = (cxt, args) => throw e;
        }
        return new CallableFunction(new SymbolicName.F(FunctionName, 1), body,
                                    new SpecificFunctionType(SequenceType.OptionalString, SequenceType.SingleBoolean));
    }

    /// <summary>Whether a node is in a language, by its <c>xml:lang</c> or its nearest ancestor's.</summary>
    /// <param name="arglang">The language.</param>
    /// <param name="target">The node.</param>
    public static bool IsLang(string arglang, INodeInfo? target)
    {
        if (arglang is null)
        {
            throw new ArgumentNullException(nameof(arglang));
        }
        string? doclang = null;
        var node = target;
        while (node is not null)
        {
            doclang = node.GetAttributeValue(NamespaceUri.Xml, "lang");
            if (doclang is not null)
            {
                break;
            }
            node = (INodeInfo?)node.Parent;
            if (node is null)
            {
                return false;
            }
        }
        if (doclang is null)
        {
            return false;
        }
        while (true)
        {
            if (string.Equals(arglang, doclang, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            var hyphen = doclang.LastIndexOf('-');
            if (hyphen < 0)
            {
                return false;
            }
            doclang = doclang.Substring(0, hyphen);
        }
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var target = arguments.Length > 1 ? (INodeInfo?)arguments[1].Head() : GetAndCheckContextItem(context);
        var arg0Val = arguments[0].Head();
        var testLang = arg0Val is null ? "" : arg0Val.StringValue;
        return BooleanValue.Get(IsLang(testLang, target));
    }

    private static INodeInfo GetAndCheckContextItem(IXPathContext context)
    {
        var current = context.ContextItem;
        if (current is null)
        {
            throw new XPathException("The context item for lang() is absent")
                .WithErrorCode("XPDY0002")
                .WithXPathContext(context);
        }
        if (current is not INodeInfo target)
        {
            throw new XPathException("The context item for lang() is not a node")
                .WithErrorCode("XPTY0004")
                .WithXPathContext(context);
        }
        return target;
    }
}
