// Ported from net/sf/saxon/functions/DocumentUri_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The function <c>fn:document-uri()</c> with one argument: the URI a document node was
/// loaded from, as the document pool knows it.
/// </summary>
internal class DocumentUri_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) =>
        arg is null ? null : GetDocumentUri((INodeInfo)arg, context);

    /// <summary>The URI a document node was loaded from, or null (for any other node, too).</summary>
    /// <param name="node">The node.</param>
    /// <param name="c">The dynamic context.</param>
    public static AnyUriValue? GetDocumentUri(INodeInfo node, IXPathContext c)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (c is null)
        {
            throw new ArgumentNullException(nameof(c));
        }
        if (node.NodeKind != Type.SaxonType.Document)
        {
            return null;
        }
        var docUri = c.Controller!.DocumentPool.GetDocumentUri(node);
        return docUri is null || docUri.Length == 0 ? null : new AnyUriValue(docUri);
    }
}
