// Ported from net/sf/saxon/expr/instruct/FixedElement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern.QName;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Expr.Instruct;

/// <summary>An instruction that creates an element whose name is known statically: an XQuery
/// direct element constructor, or a computed one with a literal name.</summary>
/// <remarks>Not ported: the schema-aware parts (strict and lax validation, <c>xsi:type</c>,
/// <c>checkPermittedContents</c>) and export.</remarks>
internal class FixedElement : ElementCreator
{
    private readonly INodeName _elementName;
    private IItemType? _itemType;

    /// <summary>Creates the instruction.</summary>
    /// <param name="elementName">The element's name.</param>
    /// <param name="namespaceBindings">The namespaces declared on the element.</param>
    /// <param name="inheritNamespacesToChildren">Whether children inherit its namespaces.</param>
    /// <param name="inheritNamespacesFromParent">Whether it inherits its parent's namespaces.</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    /// <param name="validation">The validation mode.</param>
    public FixedElement(INodeName elementName, NamespaceMap namespaceBindings, bool inheritNamespacesToChildren,
                        bool inheritNamespacesFromParent, ISchemaType? schemaType, int validation)
    {
        _elementName = elementName;
        ActiveNamespaces = namespaceBindings;
        IsBequeathNamespacesToChildren = inheritNamespacesToChildren;
        IsInheritNamespacesFromParent = inheritNamespacesFromParent;
        SetValidationAction(validation, schemaType);
        IsPreservingTypes = schemaType is null && validation == Validation.Preserve;
    }

    /// <summary>The namespaces declared on the element.</summary>
    public NamespaceMap ActiveNamespaces { get; protected set; }

    /// <summary>The element's name.</summary>
    public INodeName FixedElementName => _elementName;

    /// <summary>Gives a trace listener the element's name.</summary>
    /// <param name="consumer">Takes each property.</param>
    public override void GatherProperties(Action<string, object?> consumer) =>
        (consumer ?? throw new ArgumentNullException(nameof(consumer)))("name", FixedElementName);

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => ContentOp is null ? [] : [ContentOp];

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslElement;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        IsPreservingTypes |= !PackageData.IsSchemaAware;
        return base.Simplify();
    }

    /// <inheritdoc/>
    protected override void CheckContentSequence()
    {
        base.CheckContentSequence();
        _itemType = ComputeFixedElementItemType();
    }

    private NamedXNodeType ComputeFixedElementItemType()
    {
        var config = Configuration;
        var validation = ValidationAction;
        var schemaType = SchemaType;
        var fp = _elementName.ObtainFingerprint(config.NamePool);
        var elementNameTest = new SpecificQNameTest(_elementName.StructuredQName, config.NamePool, fp);
        if (schemaType is null)
        {
            if (validation == Validation.Strict || validation == Validation.Lax)
            {
                throw new NotSupportedException("Validating a constructed element needs a schema (Saxon-EE)");
            }
            if (validation == Validation.Preserve)
            {
                return new NamedXNodeType(SaxonType.Element, elementNameTest, AnyType.Instance, false, config);
            }
            return new NamedXNodeType(SaxonType.Element, elementNameTest, Untyped.Instance, false, config);
        }
        throw new NotSupportedException("Validating a constructed element needs a schema (Saxon-EE)");
    }

    /// <inheritdoc/>
    public override IItemType ItemType => _itemType ?? base.ItemType;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var fe = new FixedElement(_elementName, ActiveNamespaces, IsBequeathNamespacesToChildren,
                                  IsInheritNamespacesFromParent, SchemaType, ValidationAction);
        ExpressionTool.CopyLocationInfo(this, fe);
        fe.ContentExpression = ContentExpression.Copy(rebindings);
        fe.IsPreservingTypes = IsPreservingTypes;
        return fe;
    }

    /// <inheritdoc/>
    public override void OutputNamespaceNodes(IOutputter output, INodeName nodeName)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        foreach (var ns in ActiveNamespaces)
        {
            output.DeclareNamespace(ns.Prefix, ns.NamespaceUri, ReceiverOption.None);
        }
    }

    /// <inheritdoc/>
    public override string ToString() =>
        "<" + _elementName.StructuredQName.DisplayName + " {" + ContentExpression + "}/>";

    /// <inheritdoc/>
    public override string ToShortString() =>
        "<" + _elementName.StructuredQName.DisplayName + " {" + ContentExpression.ToShortString() + "}/>";

    /// <inheritdoc/>
    public override string ExpressionName => "element";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new FixedElementElaborator();

    private sealed class FixedElementElaborator : ComplexNodePushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (FixedElement)Expression;
            var contentPusher = expr.ContentExpression.MakeElaborator().ElaborateForPush();
            ISchemaType typeCode = expr.ValidationAction switch
            {
                Validation.Preserve => AnyType.Instance,
                Validation.ByType => expr.SchemaType!,
                _ => Untyped.Instance,
            };
            var properties = expr.StartElementProperties;
            var loc = expr.Location;
            return (output, context) =>
            {
                try
                {
                    var elemName = expr.FixedElementName;
                    expr.CheckNotValidating();
                    output.SystemId ??= expr.StaticBaseUriString;
                    output.StartElement(elemName, typeCode, loc, properties);
                    foreach (var ns in expr.ActiveNamespaces)
                    {
                        output.DeclareNamespace(ns.Prefix, ns.NamespaceUri, ReceiverOption.None);
                    }
                    Expression.DispatchTailCall(contentPusher(output, context));
                    output.EndElement();
                }
                catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(loc).MaybeWithContext(context)))
                {
                    throw;
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("elem", this);
        output.EmitAttribute("name", _elementName.DisplayName);
        output.EmitAttribute("nsuri", _elementName.NamespaceUri.ToString());
        var flags = InheritanceFlags;
        if (!_elementName.NamespaceUri.IsEmpty && _elementName.Prefix.Length == 0)
        {
            flags += "d"; // the default namespace
        }
        if (IsLocal)
        {
            flags += "l";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        var fsb = new System.Text.StringBuilder(256);
        if (!ActiveNamespaces.IsEmpty)
        {
            foreach (var ns in ActiveNamespaces)
            {
                var prefix = ns.Prefix;
                if (prefix != "xml")
                {
                    fsb.Append(prefix.Length == 0 ? "#" : prefix);
                    if (!ns.NamespaceUri.Equals(RetainedStaticContext!.GetUriForPrefix(prefix, true)))
                    {
                        fsb.Append('=');
                        fsb.Append(ns.NamespaceUri);
                    }
                    fsb.Append(' ');
                }
            }
            fsb.Length -= 1;
            output.EmitAttribute("namespaces", fsb.ToString());
        }
        ExportValidationAndType(output);
        ContentExpression.Export(output);
        output.EndElement();
    }
}
