// Ported from net/sf/saxon/trans/rules/DeepCopyRuleSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Trans.Rules;

/// <summary>
/// The built-in rules of <c>on-no-match="deep-copy"</c>: copy any item, with a node's
/// descendants.
/// </summary>
internal sealed class DeepCopyRuleSet : IBuiltInRuleSet
{
    private static readonly DeepCopyRuleSet InstanceWithCopyNs = new(true);
    private static readonly DeepCopyRuleSet InstanceWithNoCopyNs = new(false);

    private readonly bool _copyNamespaces;

    /// <summary>The rule set.</summary>
    /// <param name="copyNamespaces">Whether an element's namespaces are copied.</param>
    /// <returns>The rule set.</returns>
    public static DeepCopyRuleSet GetInstance(bool copyNamespaces) =>
        copyNamespaces ? InstanceWithCopyNs : InstanceWithNoCopyNs;

    private DeepCopyRuleSet(bool copyNamespaces)
    {
        _copyNamespaces = copyNamespaces;
    }

    /// <inheritdoc/>
    public void Process(IItem item, ParameterSet? parameters, ParameterSet? tunnelParams, IOutputter output,
        IXPathContext context, ILocation locationId)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        if (item is not INodeInfo node)
        {
            output.Append(item, locationId, ReceiverOption.None);
            return;
        }
        switch (node.NodeKind)
        {
            case SaxonType.Document:
            case SaxonType.Element:
                output.SystemId ??= node.BaseUri;
                var option = (_copyNamespaces ? CopyOptions.AllNamespaces : 0) | CopyOptions.TypeAnnotations;
                Navigator.Copy(node, output, option, locationId);
                return;
            case SaxonType.Text:
                output.Characters(item.UnicodeStringValue, locationId, ReceiverOption.None);
                return;
            case SaxonType.Comment:
                output.Comment(node.UnicodeStringValue, locationId, ReceiverOption.None);
                return;
            case SaxonType.ProcessingInstruction:
                output.ProcessingInstruction(node.LocalPart, node.UnicodeStringValue, locationId, ReceiverOption.None);
                return;
            case SaxonType.Attribute:
                output.Attribute(NameOfNode.MakeName(node), (ISimpleType)node.SchemaType!, node.StringValue,
                    locationId, ReceiverOption.None);
                return;
            case SaxonType.Namespace:
                output.DeclareNamespace(node.LocalPart, NamespaceUri.Of(node.StringValue), ReceiverOption.None);
                return;
        }
    }

    /// <inheritdoc/>
    public string Name => "deep-copy";

    /// <inheritdoc/>
    public IReadOnlyList<BuiltInRules> GetActionForParentNodes(int nodeKind) => [BuiltInRules.DeepCopy];
}
