// Ported from net/sf/saxon/expr/instruct/CopyOf.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Wrapper;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>Deep-copies a sequence of nodes (<c>xsl:copy-of</c>). XQuery uses it for the content of
/// a constructor under <c>declare copy-namespaces no-preserve</c>, and for <c>validate</c>.</summary>
/// <remarks>Ported in part: copying without validation. Not ported: validation (strict, lax or by
/// type, which need a schema), copying line numbers (XSLT) and copying for XQuery Update, whose
/// export flags are never set. The Java pulls copies as virtual copies (<c>VirtualCopy</c>); the port pulls them by
/// pushing into a sequence, as the Java does when it validates, except that with
/// <see cref="IsCopyAccumulators"/> it makes virtual copies, as the Java does.</remarks>
internal class CopyOf : Instruction
{
    private readonly Operand _selectOp;
    private readonly int _validation;
    private readonly ISchemaType? _schemaType;
    private readonly bool _rejectDuplicateAttributes;
    private readonly bool _validating;
    private bool _isSchemaAware = true;

    /// <summary>Creates the instruction.</summary>
    /// <param name="select">The nodes to copy.</param>
    /// <param name="copyNamespaces">Whether elements keep their in-scope namespaces.</param>
    /// <param name="validation">The validation mode.</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    /// <param name="rejectDuplicateAttributes">Whether an attribute already on the element is an error (XQuery).</param>
    public CopyOf(Expression select, bool copyNamespaces, int validation, ISchemaType? schemaType,
                  bool rejectDuplicateAttributes)
    {
        _selectOp = new Operand(this, select, OperandRole.SingleAtomic);
        IsCopyNamespaces = copyNamespaces;
        _validation = validation;
        _schemaType = schemaType;
        _validating = schemaType is not null || validation == Validation.Strict || validation == Validation.Lax;
        _rejectDuplicateAttributes = rejectDuplicateAttributes;
    }

    /// <summary>The nodes to copy.</summary>
    public Expression Select
    {
        get => _selectOp.ChildExpression;
        set => _selectOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => [_selectOp];

    /// <summary>The validation mode.</summary>
    public int ValidationAction => _validation;

    /// <summary>Whether the copies are validated.</summary>
    public bool IsValidating => _validating;

    /// <summary>The type to validate against, or null.</summary>
    public ISchemaType? SchemaType => _schemaType;

    /// <summary>Sets whether the processor is schema-aware, which affects the static type.</summary>
    public void SetSchemaAware(bool schemaAware) => _isSchemaAware = schemaAware;

    /// <summary>Whether elements keep their in-scope namespaces.</summary>
    public bool IsCopyNamespaces { get; }

    /// <summary>Whether only a document or element may be copied (XQuery's <c>validate</c>).</summary>
    public bool IsDocumentOrElementRequired { get; set; }

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => !Select.ItemType.IsPlainType;

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslCopyOf;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | ProcessMethod | WatchMethod;

    /// <summary>Whether accumulator values are copied from the source (<c>copy-accumulators="yes"</c>).</summary>
    public bool IsCopyAccumulators { get; set; }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var c = new CopyOf(Select.Copy(rebindings), IsCopyNamespaces, _validation, _schemaType, _rejectDuplicateAttributes);
        ExpressionTool.CopyLocationInfo(this, c);
        c._isSchemaAware = _isSchemaAware;
        c.IsDocumentOrElementRequired = IsDocumentOrElementRequired;
        c.IsCopyAccumulators = IsCopyAccumulators;
        return c;
    }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            var input = Select.ItemType;
            if (!_isSchemaAware)
            {
                return input;
            }
            var config = Configuration;
            var th = config.TypeHierarchy;
            if (_schemaType is not null)
            {
                var e = th.Relationship(input, NodeKindType.Element);
                if (e == Affinity.SameType || e == Affinity.SubsumedBy)
                {
                    return new NamedXNodeType(SaxonType.Element, AnyQNameTest.Instance, _schemaType, false, config);
                }
                var a = th.Relationship(input, NodeKindType.Attribute);
                if (a == Affinity.SameType || a == Affinity.SubsumedBy)
                {
                    return new NamedXNodeType(SaxonType.Attribute, AnyQNameTest.Instance, _schemaType, false, config);
                }
            }
            else
            {
                switch (_validation)
                {
                    case Validation.Preserve:
                        return input;
                    case Validation.Strip:
                        {
                            var e = th.Relationship(input, NodeKindType.Element);
                            if (e == Affinity.SameType || e == Affinity.SubsumedBy)
                            {
                                return new NamedXNodeType(SaxonType.Element, AnyQNameTest.Instance, Untyped.Instance, false, config);
                            }
                            var a = th.Relationship(input, NodeKindType.Attribute);
                            if (a == Affinity.SameType || a == Affinity.SubsumedBy)
                            {
                                return new NamedXNodeType(SaxonType.Attribute, AnyQNameTest.Instance, BuiltInAtomicType.UntypedAtomic, false, config);
                            }
                            if (e != Affinity.Disjoint || a != Affinity.Disjoint)
                            {
                                return input is INodeTest ? AnyXNodeType.Instance : AnyItemType.Instance;
                            }
                            return input;
                        }
                    case Validation.Strict:
                    case Validation.Lax:
                        if (input is INamedXNodePredicate fpTest)
                        {
                            var fp = fpTest.RequiredFingerprint;
                            if (fp != -1)
                            {
                                // The Java looks the name up in the imported schema; Saxon-HE has none,
                                // so the declaration is never found.
                                var e = th.Relationship(input, NodeKindType.Element);
                                if (e == Affinity.SameType || e == Affinity.SubsumedBy)
                                {
                                    return new NamedXNodeType(SaxonType.Element, AnyQNameTest.Instance, AnyType.Instance, false, config);
                                }
                                var a = th.Relationship(input, NodeKindType.Attribute);
                                if (a == Affinity.SameType || a == Affinity.SubsumedBy)
                                {
                                    return new NamedXNodeType(SaxonType.Attribute, AnyQNameTest.Instance, AnySimpleType.Instance, false, config);
                                }
                            }
                            else
                            {
                                var e = th.Relationship(input, NodeKindType.Element);
                                if (e == Affinity.SameType || e == Affinity.SubsumedBy)
                                {
                                    return NodeKindType.Element;
                                }
                                var a = th.Relationship(input, NodeKindType.Attribute);
                                if (a == Affinity.SameType || a == Affinity.SubsumedBy)
                                {
                                    return NodeKindType.Attribute;
                                }
                            }
                            return AnyXNodeType.Instance;
                        }
                        return input is IAtomicType ? input : AnyItemType.Instance;
                }
            }
            return Select.ItemType;
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => Select.GetStaticUType(contextItemType);

    /// <inheritdoc/>
    public override int Cardinality => Select.Cardinality;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        TypeCheckChildren(visitor, contextInfo);
        if (IsDocumentOrElementRequired)
        {
            var config = visitor.Configuration;
            Select = config.GetTypeChecker(false).StaticTypeCheck(Select, SequenceType.SingleNode,
                () => new RoleDiagnostic(RoleDiagnostic.TypeOp, "validate", 0, "XQTY0030"), visitor);
            var th = config.TypeHierarchy;
            var t = Select.ItemType;
            if (th.IsSubType(t, NodeKindType.Attribute))
            {
                throw new XPathException("validate{} expression cannot be applied to an attribute", "XQTY0030");
            }
            if (th.IsSubType(t, NodeKindType.Text))
            {
                throw new XPathException("validate{} expression cannot be applied to a text node", "XQTY0030");
            }
            if (th.IsSubType(t, NodeKindType.Comment))
            {
                throw new XPathException("validate{} expression cannot be applied to a comment node", "XQTY0030");
            }
            if (th.IsSubType(t, NodeKindType.ProcessingInstruction))
            {
                throw new XPathException("validate{} expression cannot be applied to a processing instruction node", "XQTY0030");
            }
            if (th.IsSubType(t, NodeKindType.Namespace))
            {
                throw new XPathException("validate{} expression cannot be applied to a namespace node", "XQTY0030");
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        _selectOp.Optimize(visitor, contextInfo);
        if (Literal.IsEmptySequence(Select))
        {
            return Select;
        }
        AdoptChildExpression(Select);
        if (Select.ItemType.IsPlainType)
        {
            return Select;
        }
        if (Select is Block b1)
        {
            var splitCopy = new Expression[b1.Size];
            for (var i = 0; i < splitCopy.Length; i++)
            {
                var exp = b1.Operanda[i].ChildExpression.Copy(new RebindingMap());
                splitCopy[i] = exp.ItemType.IsPlainType
                    ? exp
                    : new CopyOf(exp, IsCopyNamespaces, _validation, _schemaType, _rejectDuplicateAttributes);
            }
            return new Block(splitCopy);
        }
        return this;
    }

    private void CopyOneNode(IXPathContext context, IOutputter output, INodeInfo item, int copyOptions)
    {
        var copyBaseUri = output.SystemId is null;
        var kind = item.NodeKind;
        if (IsDocumentOrElementRequired && !(kind == SaxonType.Element || kind == SaxonType.Document))
        {
            throw new XPathException("Operand of validate expression must be a document or element node")
                .WithXPathContext(context).WithErrorCode("XQTY0030");
        }
        if (_validating)
        {
            throw new NotSupportedException("Validating a copied node needs a schema (Saxon-EE)");
        }
        switch (kind)
        {
            case SaxonType.Element:
                if (copyBaseUri)
                {
                    output.SystemId = ComputeNewBaseUri(item, StaticBaseUriString);
                }
                item.Copy(output, copyOptions, Location);
                break;
            case SaxonType.Attribute:
                try
                {
                    CopyAttribute(item, null, _validation, this, output, context, _rejectDuplicateAttributes);
                }
                catch (NoOpenStartTagException err)
                {
                    var e = new XPathException(err.Message).WithLocation(Location).WithXPathContext(context);
                    e.ErrorCodeQName = err.ErrorCodeQName;
                    throw DynamicError(Location, e, context);
                }
                break;
            case SaxonType.Text:
                output.Characters(item.UnicodeStringValue, Location, ReceiverOption.None);
                break;
            case SaxonType.ProcessingInstruction:
                if (copyBaseUri)
                {
                    output.SystemId = item.BaseUri;
                }
                output.ProcessingInstruction(item.DisplayName, item.UnicodeStringValue, Location, ReceiverOption.None);
                break;
            case SaxonType.Comment:
                output.Comment(item.UnicodeStringValue, Location, ReceiverOption.None);
                break;
            case SaxonType.Namespace:
                try
                {
                    output.DeclareNamespace(item.LocalPart, NamespaceUri.Of(item.StringValue), ReceiverOption.None);
                }
                catch (NoOpenStartTagException err)
                {
                    var e = new XPathException(err.Message).WithXPathContext(context);
                    e.ErrorCodeQName = err.ErrorCodeQName;
                    throw DynamicError(Location, e, context);
                }
                break;
            case SaxonType.Document:
                // The Java sends the copy through the schema's document validator, which without
                // validation passes it straight on.
                if (copyBaseUri)
                {
                    output.SystemId = item.BaseUri;
                }
                item.Copy(output, copyOptions, Location);
                break;
            default:
                throw new ArgumentException("Unknown node kind " + item.NodeKind);
        }
    }

    /// <summary>The base URI for a copy of an element: its <c>xml:base</c> resolved against the static
    /// base URI, or its own base URI.</summary>
    /// <param name="source">The element being copied.</param>
    /// <param name="staticBaseUri">The static base URI, or null.</param>
    /// <returns>The base URI.</returns>
    public static string? ComputeNewBaseUri(INodeInfo source, string? staticBaseUri)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        var xmlBase = source.GetAttributeValue(NamespaceUri.Xml, "base");
        if (xmlBase is null)
        {
            return source.BaseUri;
        }
        try
        {
            var xmlBaseUri = new JavaUri(xmlBase);
            if (xmlBaseUri.IsAbsolute)
            {
                return xmlBase;
            }
            if (staticBaseUri is not null)
            {
                return new JavaUri(staticBaseUri).Resolve(xmlBaseUri).ToString();
            }
            return source.BaseUri;
        }
        catch (FormatException)
        {
            return source.BaseUri;
        }
    }

    /// <summary>Copies an attribute node to the outputter.</summary>
    /// <param name="source">The attribute.</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    /// <param name="validation">The validation mode.</param>
    /// <param name="instruction">The instruction doing the copying.</param>
    /// <param name="output">The outputter.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="rejectDuplicates">Whether an attribute already on the element is an error.</param>
    public static void CopyAttribute(INodeInfo source, ISimpleType? schemaType, int validation, Instruction instruction,
                                     IOutputter output, IXPathContext context, bool rejectDuplicates)
    {
        if (source is null || instruction is null || output is null || context is null)
        {
            throw new ArgumentNullException(source is null ? nameof(source) : instruction is null ? nameof(instruction)
                                            : output is null ? nameof(output) : nameof(context));
        }
        var opt = rejectDuplicates ? ReceiverOption.RejectDuplicates : ReceiverOption.None;
        var annotation = ValidateAttribute(source, schemaType, validation, context);
        try
        {
            output.Attribute(NameOfNode.MakeName(source), annotation, source.StringValue, instruction.Location, opt);
        }
        catch (XPathException e)
        {
            if (instruction.PackageData.HostLanguage == HostLanguage.XQUERY && e.HasErrorCode("XTTE0950"))
            {
                e.SetErrorCode("XQTY0086");
            }
            throw e.MaybeWithLocation(instruction.Location).MaybeWithContext(context);
        }
    }

    /// <summary>The type annotation for a copied attribute.</summary>
    /// <param name="source">The attribute.</param>
    /// <param name="schemaType">The type to validate against, or null.</param>
    /// <param name="validation">The validation mode.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The annotation.</returns>
    public static ISimpleType ValidateAttribute(INodeInfo source, ISimpleType? schemaType, int validation, IXPathContext context)
    {
        if (source is null || context is null)
        {
            throw new ArgumentNullException(source is null ? nameof(source) : nameof(context));
        }
        ISimpleType annotation = BuiltInAtomicType.UntypedAtomic;
        if (schemaType is not null || validation == Validation.Strict || validation == Validation.Lax)
        {
            throw new NotSupportedException("Validating a copied attribute needs a schema (Saxon-EE)");
        }
        if (validation == Validation.Preserve)
        {
            annotation = (ISimpleType?)source.SchemaType ?? BuiltInAtomicType.UntypedAtomic;
            if (!annotation.Equals(BuiltInAtomicType.UntypedAtomic) && annotation.IsNamespaceSensitive)
            {
                var err = new XPathException("Cannot preserve type annotation when copying an attribute with namespace-sensitive content");
                err.SetErrorCode(context.Controller?.Executable?.HostLanguage == HostLanguage.XSLT ? "XTTE0950" : "XQTY0086");
                err.IsTypeError = true;
                throw err;
            }
        }
        return annotation;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    // A virtual copy that takes the original's accumulator values (from the Java's makeVirtualCopy,
    // for copy-accumulators="yes"). Trees are untyped in Saxon-HE, so the Java's checks of typed
    // nodes don't arise, and the Java's untyped copy for validation="strip" is the same copy.
    private VirtualCopy MakeVirtualCopy(INodeInfo item, IXPathContext context)
    {
        var vc = VirtualCopy.MakeVirtualCopy(item);
        vc.SetDropNamespaces(!IsCopyNamespaces);
        vc.TreeInfo.IsCopyAccumulators = true;
        if (PackageData.IsXslt && context.Controller is Trans.XsltController xc)
        {
            var am = xc.AccumulatorManager;
            am.SetApplicableAccumulators(vc.TreeInfo, am.GetApplicableAccumulators(item.TreeInfo));
        }
        if (item.NodeKind == SaxonType.Element)
        {
            vc.SystemId = ComputeNewBaseUri(item, StaticBaseUriString);
        }
        return vc;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CopyOfElaborator();

    private sealed class CopyOfElaborator : PushElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (CopyOf)Expression;
            var host = expr.PackageData.HostLanguage;
            var hostLanguageVersion = expr.PackageData.HostLanguageVersion;
            var push = ElaborateForPush();
            return context =>
            {
                var controller = context.Controller ?? throw new NoDynamicContextException("No controller available");
                var pipe = controller.MakePipelineConfiguration();
                var output = new SequenceCollector(pipe, 20);
                pipe.SetHostLanguage(host, hostLanguageVersion);
                try
                {
                    Expression.DispatchTailCall(push(new ComplexContentOutputter(output), context));
                }
                catch (XPathException err)
                    when (StackGuard.PassOn(err.MaybeWithLocation(expr.Location).MaybeWithContext(context)))
                {
                    throw;
                }
                return output.Sequence.Iterate();
            };
        }

        public override PushEvaluator ElaborateForPush()
        {
            var expr = (CopyOf)Expression;
            var copyOptions = (expr._validation == Validation.Skip ? 0 : CopyOptions.TypeAnnotations)
                              | (expr.IsCopyNamespaces ? CopyOptions.AllNamespaces : 0);
            var selectPull = expr.Select.MakeElaborator().ElaborateForPull();
            return (output, context) =>
            {
                var iter = selectPull(context);
                for (var item = iter.Next(); item is not null; item = iter.Next())
                {
                    if (item is INodeInfo node)
                    {
                        if (expr.IsCopyAccumulators)
                        {
                            // As in the Java, a virtual copy, which takes the original's
                            // accumulator values
                            output.Append(expr.MakeVirtualCopy(node, context), expr.Location, ReceiverOption.AllNamespaces);
                        }
                        else
                        {
                            expr.CopyOneNode(context, output, node, copyOptions);
                        }
                    }
                    else
                    {
                        output.Append(item, expr.Location, ReceiverOption.AllNamespaces);
                    }
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("copyOf", this);
        if (_validation != Validation.Skip)
        {
            output.EmitAttribute("validation", Validation.Describe(_validation));
        }
        if (_schemaType is not null)
        {
            output.EmitAttribute("type", _schemaType.StructuredQName);
        }
        var fsb = new System.Text.StringBuilder(16);
        if (IsDocumentOrElementRequired)
        {
            fsb.Append('p');
        }
        if (_rejectDuplicateAttributes)
        {
            fsb.Append('a');
        }
        if (_validating)
        {
            fsb.Append('v');
        }
        if (_isSchemaAware)
        {
            fsb.Append('s');
        }
        if (IsCopyNamespaces)
        {
            fsb.Append('c');
        }
        if (IsCopyAccumulators)
        {
            fsb.Append('m');
        }
        if (fsb.Length != 0)
        {
            output.EmitAttribute("flags", fsb.ToString());
        }
        Select.Export(output);
        output.EndElement();
    }
}
