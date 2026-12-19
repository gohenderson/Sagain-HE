// Ported from net/sf/saxon/expr/instruct/ElementCreator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Lib;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Expr.Instruct;

/// <summary>An instruction that creates an element node: the common part of
/// <see cref="FixedElement"/> and <see cref="ComputedElement"/>.</summary>
internal abstract class ElementCreator : ParentNodeConstructor
{
    /// <summary>Whether the element's in-scope namespaces are passed on to its children
    /// (copy-namespaces inherit).</summary>
    public bool IsBequeathNamespacesToChildren { get; set; } = true;

    /// <summary>Whether the element inherits the in-scope namespaces of its parent.</summary>
    public bool IsInheritNamespacesFromParent { get; set; } = true;

    /// <inheritdoc/>
    public override IItemType ItemType => NodeKindType.Element;

    /// <inheritdoc/>
    public override int Cardinality => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties() | StaticProperty.SingleDocumentNodeset;
        if (ValidationAction == Validation.Strip)
        {
            p |= StaticProperty.AllNodesUntyped;
        }
        return p;
    }

    /// <inheritdoc/>
    public override void SuppressValidation(int parentValidationMode)
    {
        if (ValidationAction == parentValidationMode && SchemaType is null)
        {
            SetValidationAction(Validation.Preserve, null);
        }
    }

    /// <inheritdoc/>
    protected override void CheckContentSequence()
    {
        IReadOnlyList<Operand> components = ContentExpression is Block block ? block.Operanda : [ContentOp!];
        var foundChild = false;
        var foundPossibleChild = false;
        foreach (var o in components)
        {
            var component = o.ChildExpression;
            var it = component.ItemType;
            if (it.IsAtomicType)
            {
                foundChild = true;
            }
            else if (it is IFunctionItemType && it is not ArrayItemType)
            {
                var which = it is MapType ? "map" : "function";
                var de = new XPathException("Cannot add a " + which + " as a child of a constructed element");
                de.SetErrorCode(IsXslt ? "XTDE0450" : "XQTY0105");
                de.SetLocation(component.Location);
                de.IsTypeError = true;
                throw de;
            }
            else if (it is INodeTest)
            {
                var maybeEmpty = Value.Cardinality.AllowsZero(component.Cardinality);
                var possibleNodeKinds = it.UType;
                if (possibleNodeKinds.Overlaps(UType.Text))
                {
                    if (component is ValueOf vo && vo.Select is StringLiteral sl)
                    {
                        if (!sl.UnicodeString.IsEmpty)
                        {
                            foundChild = true;
                        }
                    }
                    else
                    {
                        foundPossibleChild = true;
                    }
                }
                else if (!possibleNodeKinds.Overlaps(UType.ChildNodeKinds))
                {
                    if (maybeEmpty)
                    {
                        foundPossibleChild = true;
                    }
                    else
                    {
                        foundChild = true;
                    }
                }
                else if (foundChild && possibleNodeKinds.Equals(UType.Attribute) && !maybeEmpty)
                {
                    var de = new XPathException("Cannot create an attribute node after creating a child of the containing element");
                    de.SetErrorCode(IsXslt ? "XTDE0410" : "XQTY0024");
                    de.SetLocation(component.Location);
                    throw de;
                }
                else if (foundChild && possibleNodeKinds.Equals(UType.Namespace) && !maybeEmpty)
                {
                    var de = new XPathException("Cannot create a namespace node after creating a child of the containing element");
                    de.SetErrorCode(IsXslt ? "XTDE0410" : "XQTY0024");
                    de.SetLocation(component.Location);
                    throw de;
                }
                else if ((foundChild || foundPossibleChild) && possibleNodeKinds.Equals(UType.Attribute))
                {
                    Warning("Creating an attribute here will fail if previous instructions create any children",
                            "SXWN9030");
                }
                else if ((foundChild || foundPossibleChild) && possibleNodeKinds.Equals(UType.Namespace))
                {
                    Warning("Creating a namespace node here will fail if previous instructions create any children",
                            "SXWN9030");
                }
            }
        }
    }

    /// <summary>Writes the namespaces the element declares to the outputter.</summary>
    /// <param name="output">The outputter.</param>
    /// <param name="nodeName">The element's name.</param>
    public abstract void OutputNamespaceNodes(IOutputter output, INodeName nodeName);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => ProcessMethod;

    /// <summary>The flags that record the namespace inheritance (Java <c>getInheritanceFlags</c>):
    /// P (not inheriting from the parent), C (not passing on to children), V (preserving types).</summary>
    public string InheritanceFlags =>
        (IsInheritNamespacesFromParent ? "" : "P") + (IsBequeathNamespacesToChildren ? "" : "C") + (IsPreservingTypes ? "V" : "");

    /// <summary>Sets the namespace inheritance from the flags that <see cref="InheritanceFlags"/>
    /// gives, when an SEF file is loaded.</summary>
    /// <param name="flags">The flags.</param>
    public void SetInheritanceFlags(string flags)
    {
        if (flags is null)
        {
            throw new ArgumentNullException(nameof(flags));
        }
        IsInheritNamespacesFromParent = flags.IndexOf('P') < 0;
        IsBequeathNamespacesToChildren = flags.IndexOf('C') < 0;
        if (flags.IndexOf('V') >= 0)
        {
            IsPreservingTypes = true;
        }
    }

    /// <summary>The <see cref="ReceiverOption"/> flags for the element's start tag.</summary>
    internal int StartElementProperties
    {
        get
        {
            var properties = ReceiverOption.None;
            if (!IsBequeathNamespacesToChildren)
            {
                properties |= ReceiverOption.DisinheritNamespaces;
            }
            if (!IsInheritNamespacesFromParent)
            {
                properties |= ReceiverOption.RefuseNamespaces;
            }
            return properties | ReceiverOption.AllNamespaces;
        }
    }

    /// <summary>
    /// Throws if the element would need validating, which needs a schema (Saxon-EE). Where the
    /// Java asks the schema for a validator (when types aren't preserved), Saxon-HE's gives
    /// none for strip and preserve, so those go on as they are.
    /// </summary>
    internal void CheckNotValidating()
    {
        if (!IsPreservingTypes && (SchemaType is not null || ValidationAction is not (Validation.Strip or Validation.Preserve)))
        {
            throw new NotSupportedException("Validating a constructed element needs a schema (Saxon-EE)");
        }
    }

    /// <summary>Writes the validation and type attributes of an exported element constructor.</summary>
    /// <param name="output">The presenter.</param>
    protected void ExportValidationAndType(ExpressionPresenter output)
    {
        if (ValidationAction != Validation.Skip && ValidationAction != Validation.ByType)
        {
            output.EmitAttribute("validation", Validation.Describe(ValidationAction));
        }
        if (ValidationAction == Validation.ByType && SchemaType is { } type)
        {
            output.EmitAttribute("type", type.StructuredQName);
        }
    }
}
