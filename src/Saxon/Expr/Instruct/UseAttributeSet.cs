// Ported from net/sf/saxon/expr/instruct/UseAttributeSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Style;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Type.GNode;

namespace Saxon.Expr.Instruct;

/// <summary>
/// An invocation of an attribute set, made from a name in <c>use-attribute-sets</c> on a
/// literal result element, <c>xsl:element</c>, <c>xsl:copy</c> or <c>xsl:attribute-set</c>.
/// </summary>
/// <remarks>Streaming isn't ported.</remarks>
internal class UseAttributeSet : Instruction, IComponentInvocation, IContextOriginator
{
    private readonly StructuredQName _targetName;

    /// <summary>Creates the invocation.</summary>
    /// <param name="name">The name of the attribute set.</param>
    /// <param name="streamable">Whether the attribute set is declared streamable.</param>
    public UseAttributeSet(StructuredQName name, bool streamable)
    {
        _targetName = name;
        IsDeclaredStreamable = streamable;
    }

    /// <inheritdoc/>
    public override bool IsInstruction => false;

    /// <summary>Makes the invocations of a list of attribute sets, as one expression.</summary>
    /// <param name="targets">The names of the attribute sets.</param>
    /// <param name="instruction">The element that uses them.</param>
    /// <exception cref="XPathException">An attribute set is unknown.</exception>
    public static Expression MakeUseAttributeSets(IReadOnlyList<StructuredQName> targets, StyleElement instruction) =>
        MakeCompositeExpression(MakeUseAttributeSetInstructions(targets, instruction));

    /// <summary>Makes the invocations of a list of attribute sets.</summary>
    /// <param name="targets">The names of the attribute sets.</param>
    /// <param name="instruction">The element that uses them.</param>
    /// <exception cref="XPathException">An attribute set is unknown.</exception>
    public static IList<UseAttributeSet> MakeUseAttributeSetInstructions(IReadOnlyList<StructuredQName> targets, StyleElement instruction)
    {
        if (targets is null)
        {
            throw new ArgumentNullException(nameof(targets));
        }
        var list = new List<UseAttributeSet>(targets.Count);
        foreach (var name in targets)
        {
            var use = MakeUseAttributeSet(name, instruction);
            if (use is not null)
            {
                list.Add(use);
            }
        }
        return list;
    }

    /// <summary>Combines invocations of attribute sets into one expression.</summary>
    /// <param name="targets">The invocations.</param>
    public static Expression MakeCompositeExpression(IList<UseAttributeSet> targets)
    {
        if (targets is null)
        {
            throw new ArgumentNullException(nameof(targets));
        }
        if (targets.Count == 0)
        {
            return Literal.MakeEmptySequence();
        }
        if (targets.Count == 1)
        {
            return targets[0];
        }
        var exps = new Expression[targets.Count];
        for (var i = 0; i < exps.Length; i++)
        {
            exps[i] = targets[i];
        }
        return new Block(exps);
    }

    private static UseAttributeSet? MakeUseAttributeSet(StructuredQName name, StyleElement instruction)
    {
        AttributeSet target;
        if (name.HasUri(NamespaceUri.Xslt) && name.LocalPart == "original")
        {
            target = (AttributeSet)instruction.GetXslOriginal(StandardNames.XslAttributeSet)!;
        }
        else
        {
            var invokee = instruction.ContainingPackage!.GetComponent(new SymbolicName(StandardNames.XslAttributeSet, name));
            if (invokee is null)
            {
                instruction.CompileError("Unknown attribute set " + name.EQName, "XTSE0710");
                return null;
            }
            target = (AttributeSet)invokee.Actor;
        }
        var invocation = new UseAttributeSet(name, target.IsDeclaredStreamable)
        {
            TargetAttributeSet = target,
            BindingSlot = -1,
        };
        invocation.SetRetainedStaticContext(instruction.MakeRetainedStaticContext());
        return invocation;
    }

    /// <summary>Whether the attribute set is declared streamable.</summary>
    public bool IsDeclaredStreamable { get; }

    /// <summary>The attribute set invoked, if known when compiling.</summary>
    public AttributeSet? TargetAttributeSet { get; set; }

    /// <inheritdoc/>
    public int BindingSlot { get; set; } = -1;

    /// <inheritdoc/>
    public SymbolicName SymbolicName => new(StandardNames.XslAttributeSet, _targetName);

    /// <inheritdoc/>
    public Component? FixedTarget =>
        TargetAttributeSet is not null && BindingSlot < 0 ? TargetAttributeSet.DeclaringComponent : null;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => [];

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) =>
        new UseAttributeSet(_targetName, IsDeclaredStreamable)
        {
            TargetAttributeSet = TargetAttributeSet,
            BindingSlot = BindingSlot,
        };

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override IItemType ItemType => NodeKindType.Attribute;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnXsltContext | StaticProperty.DependsOnFocus;

    /// <summary>The name of the attribute set.</summary>
    public StructuredQName TargetAttributeSetName => _targetName;

    /// <inheritdoc/>
    public override string ExpressionName => "useAS";

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is UseAttributeSet use && _targetName.Equals(use._targetName);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x56423719 ^ _targetName.GetHashCode();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new UseAttributeSetElaborator();

    /// <summary>The elaborator of an attribute set invocation.</summary>
    public class UseAttributeSetElaborator : PushElaborator
    {
        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (UseAttributeSet)Expression;
            return (output, context) =>
            {
                Component? target;
                if (expr.BindingSlot < 0)
                {
                    target = expr.FixedTarget;
                }
                else
                {
                    target = context.GetTargetComponent(expr.BindingSlot)!;
                    if (target.IsHiddenAbstractComponent)
                    {
                        throw new XPathException("Cannot expand an abstract attribute set (" +
                            expr._targetName.DisplayName + ") with no implementation", "XTDE3052")
                            .WithLocation(expr.Location);
                    }
                }
                if (target is null)
                {
                    throw new InvalidOperationException("Failed to locate attribute set " + expr.TargetAttributeSetName.EQName);
                }
                var attributeSet = (AttributeSet)target.Actor;
                var c2 = context.NewContext();
                c2.SetCurrentComponent(target);
                c2.Origin = expr;
                c2.OpenStackFrame(attributeSet.StackFrameMap ?? SlotManager.Empty);
                attributeSet.Expand(output, c2);
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("useAS", this);
        output.EmitAttribute("name", _targetName);
        output.EmitAttribute("bSlot", BindingSlot);
        if (IsDeclaredStreamable)
        {
            output.EmitAttribute("flags", "s");
        }
        output.EndElement();
    }
}
