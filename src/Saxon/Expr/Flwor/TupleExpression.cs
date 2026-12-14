// Ported from net/sf/saxon/expr/flwor/TupleExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr.Flwor;

/// <summary>
/// The variables of a tuple, as references: an <c>order by</c> or <c>group by</c> clause
/// saves their values with <see cref="EvaluateTuple"/> and sets them again with
/// <see cref="SetCurrentTuple"/>.
/// </summary>
internal class TupleExpression : Expression
{
    private List<Operand> _operanda = [];

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operanda;

    /// <summary>Sets the variables.</summary>
    /// <param name="refs">References to them.</param>
    public void SetVariables(IList<LocalVariableReference> refs)
    {
        var e = new List<Operand>((refs ?? throw new ArgumentNullException(nameof(refs))).Count);
        for (var i = 0; i < refs.Count; i++)
        {
            e.Add(new Operand(this, refs[i], OperandRole.SameFocusAction));
        }
        _operanda = e;
    }

    /// <summary>How many variables there are.</summary>
    public int Size => _operanda.Count;

    /// <summary>The reference to the variable at a position.</summary>
    /// <param name="i">The position, from 0.</param>
    public LocalVariableReference GetSlot(int i) => (LocalVariableReference)_operanda[i].ChildExpression;

    /// <summary>Sets the reference to the variable at a position.</summary>
    /// <param name="i">The position, from 0.</param>
    /// <param name="reference">The reference.</param>
    public void SetSlot(int i, LocalVariableReference reference) => _operanda[i].ChildExpression = reference;

    /// <summary>Whether one of the variables is the binding.</summary>
    /// <param name="binding">The binding.</param>
    public bool IncludesBinding(IBinding binding)
    {
        foreach (var o in _operanda)
        {
            if (ReferenceEquals(((LocalVariableReference)o.ChildExpression).Binding, binding))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The item type: the Java's is a Java external object type for <c>FlworTuple</c>, which
    /// isn't ported; nothing reads it but diagnostics.
    /// </summary>
    public override IItemType ItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        foreach (var o in _operanda)
        {
            o.TypeCheck(visitor, contextInfo);
        }
        return this;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other)
    {
        if (other is not TupleExpression t2 || Size != t2.Size)
        {
            return false;
        }
        for (var i = 0; i < Size; i++)
        {
            if (!GetSlot(i).IsEqual(t2.GetSlot(i)))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var h = 77;
        foreach (var o in _operanda)
        {
            h ^= o.ChildExpression.GetHashCode();
        }
        return h;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var refs2 = new List<LocalVariableReference>(Size);
        for (var i = 0; i < Size; i++)
        {
            refs2.Add((LocalVariableReference)GetSlot(i).Copy(rebindings));
        }
        var t2 = new TupleExpression();
        ExpressionTool.CopyLocationInfo(this, t2);
        t2.SetVariables(refs2);
        return t2;
    }

    /// <summary>Not an item in the port: use <see cref="EvaluateTuple"/>.</summary>
    /// <param name="context">The dynamic context.</param>
    public override IItem? EvaluateItem(IXPathContext context) =>
        throw new NotSupportedException("A tuple isn't an item in the port; use EvaluateTuple");

    /// <summary>The variables' current values (the Java's <c>evaluateItem</c>).</summary>
    /// <param name="context">The dynamic context.</param>
    public FlworTuple<ISequence> EvaluateTuple(IXPathContext context)
    {
        var n = Size;
        var tuple = new ISequence?[n];
        for (var i = 0; i < n; i++)
        {
            tuple[i] = GetSlot(i).EvaluateVariable(context);
        }
        return new FlworTuple<ISequence>(tuple);
    }

    /// <summary>The variables' current values, each atomized to one atomic value or null, as grouping keys.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">XPTY0004 when a value atomizes to more than one item.</exception>
    public FlworTuple<AtomicValue> EvaluateItemAllAtomic(IXPathContext context)
    {
        var n = Size;
        var tuple = new AtomicValue?[n];
        for (var i = 0; i < n; i++)
        {
            ISequence v = GetSlot(i).EvaluateVariable(context);
            if (v is not (EmptySequence or AtomicValue))
            {
                v = SequenceTool.ToGroundedValue(Atomizer.GetAtomizingIterator(v.Iterate(), false));
                if (SequenceTool.GetLength(v) > 1)
                {
                    throw new XPathException("Grouping key value cannot be a sequence of more than one item", "XPTY0004");
                }
            }
            if (v is StringValue sv)
            {
                v = sv.Economize(); // bug 6446
            }
            tuple[i] = v as AtomicValue;
        }
        return new FlworTuple<AtomicValue>(tuple);
    }

    /// <inheritdoc/>
    public override string ExpressionName => "tuple";

    /// <summary>Sets the variables to a saved tuple's values.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="tuple">The tuple.</param>
    public void SetCurrentTuple(IXPathContext context, FlworTuple<ISequence> tuple)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var members = (tuple ?? throw new ArgumentNullException(nameof(tuple))).Values;
        for (var i = 0; i < Size; i++)
        {
            context.SetLocalVariable(((ILocalBinding)GetSlot(i).Binding!).LocalSlotNumber, members[i]!);
        }
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => 0;

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new System.Text.StringBuilder("tuple(");
        for (var i = 0; i < _operanda.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }
            sb.Append(_operanda[i].ChildExpression);
        }
        return sb.Append(')').ToString();
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("tuple", this);
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
