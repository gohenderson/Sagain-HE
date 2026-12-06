// Ported from net/sf/saxon/functions/InScopePrefixes.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The function <c>fn:in-scope-prefixes()</c>.</summary>
public class InScopePrefixes : SystemFunction
{
    private static readonly StringValue SvXml = new("xml");

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var element = (INodeInfo)arguments[0].Head()!;
        var result = new List<IItem>();
        foreach (var s in element.AllNamespaces!.PrefixArray)
        {
            result.Add(new StringValue(s));
        }
        result.Add(SvXml);
        return SequenceExtent.MakeSequenceExtent(result);
    }
}
