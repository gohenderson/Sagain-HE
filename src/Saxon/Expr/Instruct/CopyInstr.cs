// Ported from net/sf/saxon/expr/instruct/Copy.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// An <c>xsl:copy</c> instruction, compiled: a shallow copy of the context item. (Java
/// <c>Copy</c>, renamed because a C# class can't have a member, <see cref="Copy(RebindingMap)"/>,
/// with its own name.)
/// </summary>
/// <remarks>
/// Schema validation isn't ported (it needs Saxon-EE), so the result type is the type of the
/// context item, as the Java gives when the package isn't schema-aware, and copying with
/// validation other than preserve or strip fails. The streaming rewrite in <c>optimize</c> isn't
/// ported either.
/// </remarks>
internal class CopyInstr : ElementCreator
{
    private IItemType _selectItemType = AnyItemType.Instance;
    private IItemType? _resultItemType;

    /// <summary>Makes the instruction.</summary>
    /// <param name="copyNamespaces">Whether the element's namespaces are copied.</param>
    /// <param name="inheritNamespaces">Whether the copy's namespaces are inherited by its children.</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    /// <param name="validation">The validation mode.</param>
    public CopyInstr(bool copyNamespaces, bool inheritNamespaces, ISchemaType? schemaType, int validation)
    {
        IsCopyNamespaces = copyNamespaces;
        IsBequeathNamespacesToChildren = inheritNamespaces;
        SetValidationAction(validation, schemaType);
        IsPreservingTypes = schemaType is null && validation == Validation.Preserve;
    }

    /// <summary>Whether the element's namespaces are copied.</summary>
    public bool IsCopyNamespaces { get; set; }

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        IsPreservingTypes |= !PackageData.IsSchemaAware;
        return base.Simplify();
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (contextInfo is null)
        {
            throw new ArgumentNullException(nameof(contextInfo));
        }
        TypeCheckChildren(visitor, contextInfo);
        _selectItemType = contextInfo.ItemType;
        if (_selectItemType == ErrorType.Instance)
        {
            throw new XPathException("No context item supplied for xsl:copy", "XTTE0945")
                .AsTypeError().WithLocation(Location);
        }
        if (_selectItemType is INodeTest)
        {
            switch (_selectItemType.PrimitiveType)
            {
                case SaxonType.Element:
                    _resultItemType = NodeKindType.Element;
                    break;
                case SaxonType.Document:
                    _resultItemType = NodeKindType.Document;
                    break;
                case SaxonType.Attribute:
                case SaxonType.Text:
                case SaxonType.Comment:
                case SaxonType.ProcessingInstruction:
                case SaxonType.Namespace:
                    var dot = new ContextItemExpression();
                    ExpressionTool.CopyLocationInfo(this, dot);
                    var c = new CopyOf(dot, IsCopyNamespaces, ValidationAction, SchemaType, false);
                    ExpressionTool.CopyLocationInfo(this, c);
                    return c.TypeCheck(visitor, contextInfo);
                default:
                    _resultItemType = _selectItemType;
                    break;
            }
        }
        else
        {
            _resultItemType = _selectItemType;
        }
        CheckContentSequence();
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var copy = new CopyInstr(IsCopyNamespaces, IsBequeathNamespacesToChildren, SchemaType, ValidationAction);
        ExpressionTool.CopyLocationInfo(this, copy);
        copy.ContentExpression = ContentExpression.Copy(rebindings);
        copy._resultItemType = _resultItemType;
        return copy;
    }

    /// <summary>Sets the static type of the item being copied.</summary>
    /// <param name="type">The type.</param>
    public void SetSelectItemType(IItemType type) => _selectItemType = type;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnContextItem;

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslCopy;

    /// <inheritdoc/>
    public override IItemType ItemType => _resultItemType ??= _selectItemType;

    /// <inheritdoc/>
    public override int Cardinality => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var exp = base.Optimize(visitor, contextInfo);
        if (exp == this)
        {
            _resultItemType ??= _selectItemType;
        }
        return exp;
    }

    /// <inheritdoc/>
    public override void OutputNamespaceNodes(IOutputter output, INodeName nodeName)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        if (nodeName is null)
        {
            throw new ArgumentNullException(nameof(nodeName));
        }
        // With copy-namespaces="yes" the namespaces come from the copied node: see the elaborator
        var ns = nodeName.NamespaceBinding;
        if (!ns.IsDefaultUndeclaration)
        {
            output.DeclareNamespace(ns.Prefix, ns.NamespaceUri, ReceiverOption.None);
        }
    }

    /// <summary>Copies the unparsed entities of a document to the output.</summary>
    /// <param name="source">A node in the document.</param>
    /// <param name="output">The output.</param>
    public static void CopyUnparsedEntities(INodeInfo source, IOutputter output)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        var tree = source.TreeInfo;
        foreach (var n in tree.GetUnparsedEntityNames())
        {
            var details = tree.GetUnparsedEntity(n)!;
            output.SetUnparsedEntity(n, details[0], details[1]);
        }
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CopyElaborator();

    /// <summary>The elaborator: it copies the context item, and writes the content into an element or document copy.</summary>
    public class CopyElaborator : ComplexNodePushElaborator
    {
        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (CopyInstr)Expression;
            var contentPush = expr.ContentExpression.MakeElaborator().ElaborateForPush();
            ISchemaType typeCode = expr.ValidationAction == Validation.Preserve ? AnyType.Instance : Untyped.Instance;
            var finalProperties = expr.StartElementProperties;
            var loc = expr.Location;
            return (output, context) =>
            {
                var item = context.ContextItem
                           ?? throw new XPathException("There is no context item for xsl:copy", "XTTE0945")
                               .AsTypeError().WithLocation(loc).WithXPathContext(context);
                if (item is not INodeInfo source)
                {
                    output.Append(item, loc, ReceiverOption.AllNamespaces);
                    return null;
                }
                switch (source.NodeKind)
                {
                    case SaxonType.Element:
                        try
                        {
                            var elemName = NameOfNode.MakeName(source);
                            expr.CheckNotValidating();
                            output.SystemId ??= source.BaseUri;
                            output.StartElement(elemName, typeCode, loc, finalProperties);
                            if (expr.IsCopyNamespaces)
                            {
                                output.Namespaces(source.AllNamespaces!, ReceiverOption.NamespaceOk);
                            }
                            else
                            {
                                var ns = elemName.NamespaceBinding;
                                if (!ns.IsDefaultUndeclaration)
                                {
                                    output.DeclareNamespace(ns.Prefix, ns.NamespaceUri, ReceiverOption.None);
                                }
                            }
                            Expression.DispatchTailCall(contentPush(output, context));
                            output.EndElement();
                        }
                        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(loc).MaybeWithContext(context)))
                        {
                            throw;
                        }
                        break;
                    case SaxonType.Attribute:
                        if (expr.SchemaType is IComplexType)
                        {
                            throw new XPathException("Cannot copy an attribute when the type requested for validation is a complex type",
                                "XTTE1535", context).WithLocation(loc);
                        }
                        try
                        {
                            CopyOf.CopyAttribute(source, (ISimpleType?)expr.SchemaType, expr.ValidationAction, expr, output, context, false);
                        }
                        catch (NoOpenStartTagException err)
                        {
                            throw DynamicError(loc, err.WithXPathContext(context), context);
                        }
                        break;
                    case SaxonType.Text:
                        output.Characters(source.UnicodeStringValue, loc, ReceiverOption.None);
                        break;
                    case SaxonType.ProcessingInstruction:
                        output.ProcessingInstruction(source.DisplayName, source.UnicodeStringValue, loc, ReceiverOption.None);
                        break;
                    case SaxonType.Comment:
                        output.Comment(source.UnicodeStringValue, loc, ReceiverOption.None);
                        break;
                    case SaxonType.Namespace:
                        output.DeclareNamespace(source.LocalPart, NamespaceUri.Of(source.StringValue), ReceiverOption.None);
                        break;
                    case SaxonType.Document:
                        expr.CheckNotValidating();
                        output.SystemId ??= source.BaseUri;
                        output.StartDocument(ReceiverOption.None);
                        CopyUnparsedEntities(source, output);
                        Expression.DispatchTailCall(contentPush(output, context));
                        output.EndDocument();
                        break;
                    default:
                        throw new ArgumentException("Unknown node kind " + source.NodeKind);
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("copy", this);
        ExportValidationAndType(output);
        var flags = "";
        if (IsCopyNamespaces)
        {
            flags = "c";
        }
        if (IsBequeathNamespacesToChildren)
        {
            flags += "i";
        }
        if (IsInheritNamespacesFromParent)
        {
            flags += "n";
        }
        if (IsLocal)
        {
            flags += "l";
        }
        output.EmitAttribute("flags", flags);
        output.EmitAttribute("sit", SequenceType.MakeSequenceType(_selectItemType, Cardinality).ToAlphaCode());
        output.SetChildRole("content");
        ContentExpression.Export(output);
        output.EndElement();
    }
}
