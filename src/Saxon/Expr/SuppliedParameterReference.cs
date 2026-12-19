// Ported from net/sf/saxon/expr/SuppliedParameterReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A reference to the value supplied for a parameter, before any conversion: used in the
/// conversion code of a stylesheet parameter (<c>xsl:param</c>).
/// </summary>
internal class SuppliedParameterReference : Expression
{
    private SequenceType? _type;

    /// <summary>Makes the reference.</summary>
    /// <param name="slot">The parameter's slot in the stack frame, or -1 to take the value off the stack.</param>
    public SuppliedParameterReference(int slot)
    {
        SlotNumber = slot;
    }

    /// <summary>The parameter's slot number.</summary>
    public int SlotNumber { get; }

    /// <summary>Sets the type of the supplied value, if it is known.</summary>
    /// <param name="type">The type.</param>
    public void SetSuppliedType(SequenceType type) => _type = type;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override IItemType ItemType => _type?.PrimaryType ?? AnyItemType.Instance;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnLocalVariables;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => _type?.Cardinality ?? StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override bool SupportsLazyEvaluation() => false;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new SuppliedParameterReference(SlotNumber);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod | IterateMethod;

    /// <summary>The value supplied for the parameter.</summary>
    /// <param name="c">The dynamic context.</param>
    /// <exception cref="InvalidOperationException">No value has been set for the parameter.</exception>
    public ISequence EvaluateVariable(IXPathContext c)
    {
        if (c is null)
        {
            throw new ArgumentNullException(nameof(c));
        }
        if (SlotNumber == -1)
        {
            return c.StackFrame.PopDynamicValue();
        }
        return c.EvaluateLocalVariable(SlotNumber)
               ?? throw new InvalidOperationException("No value has been set for parameter " + SlotNumber);
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => EvaluateVariable(context).Iterate();

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => EvaluateVariable(context).Head();

    /// <inheritdoc/>
    public override string ExpressionName => "supplied";

    /// <inheritdoc/>
    public override string ToString() => "suppliedParam(" + SlotNumber + ")";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SuppliedParameterReferenceElaborator();

    /// <summary>The elaborator: it reads the parameter's slot.</summary>
    public class SuppliedParameterReferenceElaborator : PullElaborator
    {
        private int Slot => ((SuppliedParameterReference)Expression).SlotNumber;

        /// <inheritdoc/>
        public override ISequenceEvaluator Eagerly() => new LocalVariableEvaluator(Slot);

        /// <inheritdoc/>
        public override ISequenceEvaluator Lazily(bool repeatable, bool lazyEvaluationRequired) => Eagerly();

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var slot = Slot;
            return context => context.EvaluateLocalVariable(slot)!.Iterate();
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var slot = Slot;
            return (output, context) =>
            {
                using var value = context.EvaluateLocalVariable(slot)!.Iterate();
                IItem? item;
                while ((item = value.Next()) is not null)
                {
                    output.Append(item);
                }
                return null;
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var slot = Slot;
            return context => context.EvaluateLocalVariable(slot)!.Head();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("supplied", this);
        output.EmitAttribute("slot", SlotNumber);
        if (_type is not null)
        {
            output.EmitAttribute("sType", AlphaCode.FromSequenceType(_type));
        }
        output.EndElement();
    }
}
