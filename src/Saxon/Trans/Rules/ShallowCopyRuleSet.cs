// Ported from net/sf/saxon/trans/rules/ShallowCopyRuleSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Type;

namespace Sagain.Trans.Rules;

/// <summary>
/// The built-in rules of <c>on-no-match="shallow-copy"</c>: copy a node without its content,
/// apply templates to an element's attributes and children and to a document's children, and
/// copy any other item.
/// </summary>
internal class ShallowCopyRuleSet : IBuiltInRuleSet
{
    private static readonly ShallowCopyRuleSet InstanceWithCopyNs = new(true);
    private static readonly ShallowCopyRuleSet InstanceWithNoCopyNs = new(false);

    private readonly bool _copyNamespaces;

    /// <summary>The rule set.</summary>
    /// <param name="copyNamespaces">Whether an element's namespaces are copied.</param>
    /// <returns>The rule set.</returns>
    public static ShallowCopyRuleSet GetInstance(bool copyNamespaces) =>
        copyNamespaces ? InstanceWithCopyNs : InstanceWithNoCopyNs;

    /// <summary>Creates the rule set.</summary>
    /// <param name="copyNamespaces">Whether an element's namespaces are copied.</param>
    protected ShallowCopyRuleSet(bool copyNamespaces)
    {
        _copyNamespaces = copyNamespaces;
    }

    /// <inheritdoc/>
    public virtual void Process(IItem item, ParameterSet? parameters, ParameterSet? tunnelParams, IOutputter output,
        IXPathContext context, ILocation locationId)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (item is not INodeInfo node)
        {
            output.Append(item, locationId, ReceiverOption.None);
            return;
        }
        switch (node.NodeKind)
        {
            case SaxonType.Document:
                {
                    var pipe = output.PipelineConfiguration;
                    output.SystemId ??= node.BaseUri;
                    output.StartDocument(ReceiverOption.None);
                    var c2 = context.NewContext();
                    c2.Origin = this;
                    c2.TrackFocus(node.IterateChildAxis(AnyGNode.Instance));
                    c2.SetCurrentComponent(c2.CurrentMode); // Bug 3508
                    pipe.XPathContext = c2;
                    Expression.DispatchTailCall(CurrentMode(context).ApplyTemplates(parameters, tunnelParams, null, output, c2, locationId));
                    output.EndDocument();
                    pipe.XPathContext = context;
                    break;
                }
            case SaxonType.Element:
                {
                    var schemaAware = context.Controller?.Executable?.IsSchemaAware ?? false;
                    var pipe = output.PipelineConfiguration;
                    output.SystemId ??= node.BaseUri;
                    output.StartElement(NameOfNode.MakeName(node), schemaAware ? AnyType.Instance : Untyped.Instance,
                        locationId, ReceiverOption.None);
                    if (_copyNamespaces && node.AllNamespaces is { } namespaces)
                    {
                        foreach (var ns in namespaces)
                        {
                            output.DeclareNamespace(ns.Prefix, ns.NamespaceUri, ReceiverOption.None);
                        }
                    }
                    var c2 = context.NewContext();
                    c2.SetCurrentComponent(c2.CurrentMode); // Bug 3508
                    pipe.XPathContext = c2;
                    var attributes = node.IterateAttributeAxis(AnyGNode.Instance);
                    if (attributes != Tree.Iter.EmptyIterator.Instance)
                    {
                        c2.Origin = this;
                        c2.TrackFocus(attributes);
                        Expression.DispatchTailCall(CurrentMode(c2).ApplyTemplates(parameters, tunnelParams, null, output, c2, locationId));
                    }
                    if (node.HasChildNodes)
                    {
                        c2.TrackFocus(node.IterateChildAxis(AnyGNode.Instance));
                        Expression.DispatchTailCall(CurrentMode(c2).ApplyTemplates(parameters, tunnelParams, null, output, c2, locationId));
                    }
                    output.EndElement();
                    pipe.XPathContext = context;
                    break;
                }
            case SaxonType.Text:
                output.Characters(node.UnicodeStringValue, locationId, ReceiverOption.None);
                break;
            case SaxonType.Comment:
                output.Comment(node.UnicodeStringValue, locationId, ReceiverOption.None);
                break;
            case SaxonType.ProcessingInstruction:
                output.ProcessingInstruction(node.LocalPart, node.UnicodeStringValue, locationId, ReceiverOption.None);
                break;
            case SaxonType.Attribute:
                output.Attribute(NameOfNode.MakeName(node), (ISimpleType)node.SchemaType!, node.StringValue,
                    locationId, ReceiverOption.None);
                break;
            case SaxonType.Namespace:
                output.DeclareNamespace(node.LocalPart, NamespaceUri.Of(node.StringValue), ReceiverOption.None);
                break;
        }
    }

    private static Mode CurrentMode(IXPathContext context) =>
        (context.CurrentMode ?? throw new InvalidOperationException("No current mode")).Mode;

    /// <inheritdoc/>
    public string Name => "shallow-copy";

    /// <inheritdoc/>
    public IReadOnlyList<BuiltInRules> GetActionForParentNodes(int nodeKind) =>
        [BuiltInRules.ShallowCopy, BuiltInRules.ApplyTemplatesToAttributes, BuiltInRules.ApplyTemplatesToChildren];
}
