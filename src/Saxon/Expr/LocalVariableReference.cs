// Ported from net/sf/saxon/expr/LocalVariableReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Expr;

/// <summary>A reference to a local variable, which has a slot in the stack frame.</summary>
internal class LocalVariableReference : VariableReference
{
    /// <summary>A reference to a local variable not bound yet.</summary>
    /// <param name="name">The variable's name.</param>
    public LocalVariableReference(StructuredQName name)
        : base(name)
    {
    }

    /// <summary>A reference to a local binding.</summary>
    /// <param name="binding">The binding.</param>
    public LocalVariableReference(ILocalBinding binding)
        : base(binding)
    {
    }

    /// <summary>The variable's slot number (-999 until allocated).</summary>
    public int SlotNumber { get; set; } = -999;

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">The binding isn't known.</exception>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (rebindings is null)
        {
            throw new ArgumentNullException(nameof(rebindings));
        }
        if (Binding is null)
        {
            throw new NotSupportedException("Cannot copy a variable reference whose binding is unknown");
        }
        var reference = new LocalVariableReference(VariableName);
        reference.CopyFrom(this);
        reference.SlotNumber = SlotNumber;
        var newBinding = rebindings.Get(Binding);
        if (newBinding is not null)
        {
            reference.Binding = newBinding;
        }
        reference.Binding!.AddReference(reference, IsInLoop);
        return reference;
    }

    /// <summary>The local binding, or null if not fixed up (Java <c>getBinding</c>, <c>setBinding</c>).</summary>
    public ILocalBinding? LocalBinding
    {
        get => (ILocalBinding?)Binding;
        set => Binding = value;
    }

    /// <inheritdoc/>
    public override ISequence EvaluateVariable(IXPathContext c)
    {
        if (c is null)
        {
            throw new ArgumentNullException(nameof(c));
        }
        var slots = c.StackFrame.Slots;
        if (SlotNumber >= 0 && SlotNumber < slots.Length)
        {
            return slots[SlotNumber]!;
        }
        if (SlotNumber == -999)
        {
            if (Binding is not null)
            {
                SlotNumber = LocalBinding!.LocalSlotNumber;
                if (SlotNumber >= 0 && SlotNumber < slots.Length)
                {
                    return slots[SlotNumber]!;
                }
            }
            throw new InvalidOperationException("Local variable $" + DisplayName + " has not been allocated a stack frame slot");
        }
        var actual = slots.Length;
        throw new InvalidOperationException("Local variable $" + DisplayName + " uses slot "
                                            + SlotNumber + " but " + (actual == 0 ? "no" : "only " + actual) + " slots" +
                                            " are allocated on the stack frame");
    }

    /// <inheritdoc/>
    public override string ExpressionName => "locVarRef";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LocalVariableReferenceElaborator();

    /// <summary>The elaborator for a local variable reference: it reads the variable's slot.</summary>
    public class LocalVariableReferenceElaborator : PullElaborator
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">The reference has no slot number yet.</exception>
        public override Expression Expression
        {
            get => base.Expression;
            set
            {
                if (((LocalVariableReference)value).SlotNumber < 0)
                {
                    throw new InvalidOperationException("Can't elaborate a local variable reference before slot numbers have been allocated");
                }
                base.Expression = value;
            }
        }

        private int Slot => ((LocalVariableReference)Expression).SlotNumber;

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
            var expr = Expression;
            return (output, context) =>
            {
                try
                {
                    var value = context.EvaluateLocalVariable(slot)!.Iterate();
                    for (var it = value.Next(); it is not null; it = value.Next())
                    {
                        output.Append(it);
                    }
                    return null;
                }
                catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(expr.Location).MaybeWithContext(context)))
                {
                    throw;
                }
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var slot = Slot;
            var expr = Expression;
            return context =>
            {
                try
                {
                    return context.EvaluateLocalVariable(slot)!.Head();
                }
                catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(expr.Location).MaybeWithContext(context)))
                {
                    throw;
                }
            };
        }
    }
}
