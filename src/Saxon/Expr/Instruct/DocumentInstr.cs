// Ported from net/sf/saxon/expr/instruct/DocumentInstr.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;
using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Str;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Tree.Tiny;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Expr.Instruct;

/// <summary>An instruction that creates a document node: XQuery's <c>document {...}</c>, or
/// <c>xsl:document</c>.</summary>
/// <remarks>A text-only document (an XSLT temporary tree holding only text) is built as a tiny
/// tree with one text node, where the Java uses its lighter <c>TextFragmentValue</c>; the
/// result is the same (see ARCHITECTURE.md, "Differences"). Not ported: validation, which
/// needs a schema; export.</remarks>
internal class DocumentInstr : ParentNodeConstructor
{
    private readonly Statistics _treeStatistics = new();

    /// <summary>Creates the instruction.</summary>
    /// <param name="textOnly">Whether the content is text only (XSLT temporary trees).</param>
    /// <param name="constantText">The text, if it is text only and constant; otherwise null.</param>
    public DocumentInstr(bool textOnly, UnicodeString? constantText)
    {
        IsTextOnly = textOnly;
        ConstantText = constantText;
    }

    /// <summary>Whether the content is text only.</summary>
    public bool IsTextOnly { get; }

    /// <summary>The text, if it is text only and constant.</summary>
    public UnicodeString? ConstantText { get; }

    /// <summary>For a text-only document, an expression that gives its string value as an
    /// <c>xs:untypedAtomic</c>.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="InvalidOperationException">The document isn't text only.</exception>
    public Expression GetStringValueExpression()
    {
        if (!IsTextOnly)
        {
            throw new InvalidOperationException("GetStringValueExpression() called on non-text-only document instruction");
        }
        if (ConstantText is not null)
        {
            return new StringLiteral(StringValue.MakeUntypedAtomic(ConstantText));
        }
        if (ContentExpression is ValueOf valueOf)
        {
            return valueOf.ConvertToCastAsString();
        }
        var fn = SystemFunction.MakeCall(
            "string-join", RetainedStaticContext, ContentExpression, new StringLiteral(StringValue.EmptyString));
        var cast = new CastExpression(fn, BuiltInAtomicType.UntypedAtomic, false);
        ExpressionTool.CopyLocationInfo(this, cast);
        return cast;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => ContentOp is null ? [] : [ContentOp];

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslDocument;

    /// <inheritdoc/>
    protected override void CheckContentSequence() => CheckContentSequence(ContentOp!, ValidationAction, SchemaType);

    /// <summary>Checks the content of a document node statically.</summary>
    /// <param name="content">The content operand.</param>
    /// <param name="validation">The validation mode.</param>
    /// <param name="type">The type to validate against, or null.</param>
    protected internal static void CheckContentSequence(Operand content, int validation, ISchemaType? type)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        IReadOnlyList<Operand> components = content.ChildExpression is Block block ? block.Operanda : [content];
        var elementCount = 0;
        var isXslt = content.ChildExpression.PackageData.IsXslt;
        foreach (var o in components)
        {
            var component = o.ChildExpression;
            var it = component.ItemType;
            if (it is INodeTest)
            {
                var possibleNodeKinds = it.UType;
                if (possibleNodeKinds.Equals(UType.Attribute))
                {
                    var de = new XPathException("Cannot create an attribute node whose parent is a document node");
                    de.SetErrorCode(isXslt ? "XTDE0420" : "XPTY0004");
                    de.SetLocation(component.Location);
                    throw de;
                }
                if (possibleNodeKinds.Equals(UType.Namespace))
                {
                    var de = new XPathException("Cannot create a namespace node whose parent is a document node");
                    de.SetErrorCode(isXslt ? "XTDE0420" : "XQTY0024");
                    de.SetLocation(component.Location);
                    throw de;
                }
                if (possibleNodeKinds.Equals(UType.Element))
                {
                    elementCount++;
                    if (elementCount > 1 &&
                        (validation == Validation.Strict || validation == Validation.Lax || type is not null))
                    {
                        var de = new XPathException("A valid document must have only one child element");
                        de.SetErrorCode(isXslt ? "XTTE1550" : "XQDY0061");
                        de.SetLocation(component.Location);
                        throw de;
                    }
                    if (validation == Validation.Strict && component is FixedElement)
                    {
                        throw new NotSupportedException("Validating a constructed document needs a schema (Saxon-EE)");
                    }
                }
            }
        }
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties() | StaticProperty.SingleDocumentNodeset;
        if (ValidationAction == Validation.Skip)
        {
            p |= StaticProperty.AllNodesUntyped;
        }
        return p;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var doc = new DocumentInstr(IsTextOnly, ConstantText);
        ExpressionTool.CopyLocationInfo(this, doc);
        doc.ContentExpression = ContentExpression.Copy(rebindings);
        doc.SetValidationAction(ValidationAction, SchemaType);
        return doc;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => NodeKindType.Document;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new DocumentInstrElaborator();

    private sealed class DocumentInstrElaborator : PushElaborator
    {
        // Java TextFragmentValue.makeTextFragment: a document node holding the text, if any.
        private static INodeInfo MakeTextFragment(IXPathContext context, UnicodeString text, string? baseUri)
        {
            var controller = context.Controller ?? throw new NoDynamicContextException("No controller available");
            var builder = new TinyBuilder(controller.MakePipelineConfiguration())
            {
                Durability = Durability.Temporary,
                BaseUri = baseUri,
            };
            builder.SystemId = baseUri;
            builder.Open();
            builder.StartDocument(ReceiverOption.None);
            if (text.Length != 0)
            {
                builder.Characters(text, Loc.None, ReceiverOption.None);
            }
            builder.EndDocument();
            builder.Close();
            return builder.CurrentRoot!;
        }

        public override PushEvaluator ElaborateForPush()
        {
            var expr = (DocumentInstr)Expression;
            if (expr.IsTextOnly)
            {
                var evalAsItem = ElaborateForItem();
                var loc = expr.Location;
                return (output, context) =>
                {
                    var item = evalAsItem(context);
                    if (item is not null)
                    {
                        output.Append(item, loc, ReceiverOption.AllNamespaces);
                    }
                    return null;
                };
            }
            var content = expr.ContentExpression.MakeElaborator().ElaborateForPush();
            if (!expr.IsPreservingTypes && expr.ValidationAction is not (Validation.Skip or Validation.Strip))
            {
                return (_, _) => throw new NotSupportedException("Validating a constructed document needs a schema (Saxon-EE)");
            }
            // Without validation (skip or strip, as an SEF file gives a temporary tree), Saxon-HE's
            // nodes have no type annotations to strip, so the document is built as it is.
            return (output, context) =>
            {
                output.SystemId = expr.StaticBaseUriString;
                output.StartDocument(ReceiverOption.None);
                Expression.DispatchTailCall(content(output, context));
                output.EndDocument();
                return null;
            };
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (DocumentInstr)Expression;
            var staticBaseUri = expr.StaticBaseUriString;
            if (expr.IsTextOnly)
            {
                if (expr.ConstantText is { } text)
                {
                    return context => MakeTextFragment(context, text, staticBaseUri);
                }
                var textEval = expr.ContentExpression.MakeElaborator().ElaborateForPull();
                return context =>
                {
                    var sb = new UnicodeBuilder();
                    var iter = textEval(context);
                    for (var item = iter.Next(); item is not null; item = iter.Next())
                    {
                        sb.Accept(item.UnicodeStringValue);
                    }
                    return MakeTextFragment(context, sb.ToUnicodeString(), staticBaseUri);
                };
            }
            var contentEval = expr.ContentExpression.MakeElaborator().ElaborateForPush();
            var hostLanguage = expr.PackageData.HostLanguage;
            var hostLanguageVersion = expr.PackageData.HostLanguageVersion;
            return context =>
            {
                try
                {
                    var controller = context.Controller ?? throw new NoDynamicContextException("No controller available");
                    var pipe = controller.MakePipelineConfiguration();
                    var builder = controller.MakeBuilder();
                    builder.UseEventLocation = false;
                    builder.Durability = Durability.Temporary;
                    if (builder is TinyBuilder tiny)
                    {
                        tiny.Statistics = expr._treeStatistics;
                    }
                    builder.BaseUri = staticBaseUri;
                    pipe.SetHostLanguage(hostLanguage, hostLanguageVersion);
                    builder.PipelineConfiguration = pipe;
                    var output = ComplexContentOutputter.MakeComplexContentReceiver(builder);
                    output.Open();
                    output.StartDocument(ReceiverOption.None);
                    Expression.DispatchTailCall(contentEval(output, context));
                    output.EndDocument();
                    output.Close();
                    return builder.CurrentRoot;
                }
                catch (XPathException e)
                {
                    throw e.MaybeWithLocation(expr.Location).MaybeWithContext(context);
                }
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("doc", this);
        if (!output.Options.Relocatable)
        {
            output.EmitAttribute("base", StaticBaseUriString);
        }
        var flags = "";
        if (IsTextOnly)
        {
            flags += "t";
        }
        if (IsLocal)
        {
            flags += "l";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        if (ConstantText is not null)
        {
            output.EmitAttribute("text", ConstantText.ToString());
        }
        if (ValidationAction != Validation.Skip && ValidationAction != Validation.ByType)
        {
            output.EmitAttribute("validation", Validation.Describe(ValidationAction));
        }
        if (SchemaType is { } schemaType)
        {
            output.EmitAttribute("type", schemaType.StructuredQName);
        }
        ContentExpression.Export(output);
        output.EndElement();
    }
}
