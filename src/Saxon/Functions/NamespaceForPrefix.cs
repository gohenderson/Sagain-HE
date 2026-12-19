// Ported from net/sf/saxon/functions/NamespaceForPrefix.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:namespace-uri-for-prefix()</c>.</summary>
internal class NamespaceForPrefix : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var result = NamespaceUriForPrefix((StringValue?)arguments[0].Head(), (INodeInfo)arguments[1].Head()!);
        return SequenceTool.ItemOrEmpty(result);
    }

    private static AnyUriValue? NamespaceUriForPrefix(StringValue? p, INodeInfo element)
    {
        var prefix = p is null ? "" : p.StringValue;
        var resolver = element.AllNamespaces!;
        var uri = resolver.GetUriForPrefix(prefix, true);
        if (uri is null || uri.IsEmpty)
        {
            return null;
        }
        return new AnyUriValue(uri.ToString());
    }
}
