// Ported from net/sf/saxon/expr/instruct/ParentNodeConstructor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>An instruction that creates a document or element node: it has a content expression
/// and a validation action.</summary>
/// <remarks>The Java keeps the validation action in a <c>ParseOptions</c> together with a
/// <c>Schema</c>; Saxon-HE has no schemas, so the port keeps the mode and the top-level type
/// only (<see cref="ValidationAction"/>, <see cref="SchemaType"/>).</remarks>
internal abstract class ParentNodeConstructor : Instruction
{
    private static readonly OperandRole SameFocusContent =
        new(0, OperandUsage.Absorption, SequenceType.AnySequence);

    private int? _validationMode;
    private ISchemaType? _topLevelType;

    /// <summary>The content expression's operand, once it is set.</summary>
    protected Operand? ContentOp { get; private set; }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => ContentOp is null ? [] : [ContentOp];

    /// <summary>Whether type annotations are kept (the validation action is preserve, or nothing
    /// needs stripping).</summary>
    public bool IsPreservingTypes { get; protected set; } = true;

    /// <summary>The type the result is validated against, if any.</summary>
    public ISchemaType? SchemaType => _validationMode is null ? null : _topLevelType;

    /// <summary>Sets the validation mode and the type to validate against.</summary>
    /// <param name="mode">The mode, a <see cref="Validation"/> code.</param>
    /// <param name="schemaType">The type, or null.</param>
    public void SetValidationAction(int mode, ISchemaType? schemaType)
    {
        IsPreservingTypes = mode == Validation.Preserve && schemaType is null;
        if (!IsPreservingTypes)
        {
            if (ReferenceEquals(schemaType, Untyped.Instance))
            {
                _validationMode = Validation.Skip;
            }
            else
            {
                _validationMode = mode;
                _topLevelType = schemaType;
            }
        }
    }

    /// <summary>The validation mode: <see cref="Validation.Preserve"/> unless set.</summary>
    public int ValidationAction => _validationMode ?? Validation.Preserve;

    /// <summary>Records that no type annotations need stripping.</summary>
    public void SetNoNeedToStrip() => IsPreservingTypes = true;

    /// <summary>The content expression.</summary>
    public Expression ContentExpression
    {
        get => ContentOp?.ChildExpression!;
        set
        {
            if (ContentOp is null)
            {
                ContentOp = new Operand(this, value, SameFocusContent);
            }
            else
            {
                ContentOp.ChildExpression = value;
            }
        }
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override int Cardinality => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        TypeCheckChildren(visitor, contextInfo);
        CheckContentSequence();
        return this;
    }

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <summary>Checks the content statically, for nodes that can't go in this kind of node.</summary>
    protected abstract void CheckContentSequence();

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        OptimizeChildren(visitor, contextInfo);
        if (!Literal.IsEmptySequence(ContentExpression))
        {
            if (ContentExpression is Block block)
            {
                ContentExpression = block.MergeAdjacentTextInstructions();
            }
            // The Java makes copy operations explicit here when optimizing for streaming,
            // which is Saxon-EE only.
        }
        if (visitor.StaticContext.PackageData.IsSchemaAware)
        {
            if (ValidationAction == Validation.Strip)
            {
                if (ContentExpression.HasSpecialProperty(StaticProperty.AllNodesUntyped))
                {
                    SetNoNeedToStrip();
                }
                var contentType = ContentExpression.ItemType.UType;
                if (!contentType.Overlaps(UType.Document.Union(UType.Element).Union(UType.Attribute)))
                {
                    SetNoNeedToStrip();
                }
            }
        }
        else
        {
            SetValidationAction(Validation.Strip, null);
            SetNoNeedToStrip();
        }
        return this;
    }

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => true;

    /// <inheritdoc/>
    public override bool AlwaysCreatesNewNodes => true;

    /// <summary>Whether the result only goes into the content of another node being
    /// constructed (see <see cref="ExpressionTool.IsLocalConstructor"/>).</summary>
    public bool IsLocal => ExpressionTool.IsLocalConstructor(this);
}
