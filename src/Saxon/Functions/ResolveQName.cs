// Ported from net/sf/saxon/functions/ResolveQName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:resolve-QName()</c>.</summary>
internal class ResolveQName : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var lex = (AtomicValue?)arguments[0].Head();
        if (lex is null)
        {
            return EmptySequence.Instance;
        }
        return DoResolveQName(lex.StringValue, (INodeInfo)arguments[1].Head()!);
    }

    /// <summary>Resolves a lexical QName using the in-scope namespaces of an element.</summary>
    /// <param name="lexicalQName">The lexical QName.</param>
    /// <param name="element">The element.</param>
    /// <exception cref="Trans.XPathException">The name isn't valid, or its prefix isn't declared.</exception>
    public static QNameValue DoResolveQName(string lexicalQName, INodeInfo element)
    {
        if (element is null)
        {
            throw new ArgumentNullException(nameof(element));
        }
        INamespaceResolver resolver = element.AllNamespaces!;
        var qName = StructuredQName.FromLexicalQName(lexicalQName, true, 0, resolver);
        return new QNameValue(qName, BuiltInAtomicType.QName);
    }
}
