// Ported from net/sf/saxon/ma/arrays/SquareArrayConstructor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Ma.Arrays;

/// <summary>A square array constructor, <c>[a, b, c]</c>: each operand gives one member.</summary>
/// <remarks>
/// Not ported: <c>getStreamerName</c> (streaming). The Java's
/// <c>evaluateItem</c> evaluates each operand with <c>ExpressionTool.eagerEvaluate</c>; here it
/// goes through the elaborator, which evaluates them eagerly too.
/// </remarks>
internal class SquareArrayConstructor : Expression, IPingable
{
    private readonly Operand[] _operanda;
    private double _numberOfCalls;
    private double _numberOfConversions;

    /// <summary>Creates the constructor.</summary>
    /// <param name="children">The member expressions.</param>
    public SquareArrayConstructor(IList<Expression> children)
    {
        if (children is null)
        {
            throw new ArgumentNullException(nameof(children));
        }
        foreach (var e in children)
        {
            AdoptChildExpression(e);
        }
        _operanda = new Operand[children.Count];
        for (var i = 0; i < _operanda.Length; i++)
        {
            _operanda[i] = new Operand(this, children[i], OperandRole.Navigate);
        }
    }

    /// <summary>The number of members.</summary>
    public int NumberOfOperands => _operanda.Length;

    /// <summary>An operand.</summary>
    /// <param name="i">Its position, counted from 0.</param>
    public Operand GetOperand(int i) => _operanda[i];

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operanda;

    /// <inheritdoc/>
    public override string ExpressionName => "SquareArrayConstructor";

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => 0;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other)
    {
        if (other is not SquareArrayConstructor ab2 || ab2._operanda.Length != _operanda.Length)
        {
            return false;
        }
        for (var i = 0; i < _operanda.Length; i++)
        {
            if (!_operanda[i].ChildExpression.Equals(ab2._operanda[i].ChildExpression))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var h = 0x778b92a0;
        foreach (var o in _operanda)
        {
            h ^= o.ChildExpression.GetHashCode();
        }
        return h;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var e = base.TypeCheck(visitor, contextInfo);
        return !ReferenceEquals(e, this) ? e : PreEvaluate(visitor);
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var e = base.Optimize(visitor, contextInfo);
        return !ReferenceEquals(e, this) ? e : PreEvaluate(visitor);
    }

    private Expression PreEvaluate(ExpressionVisitor visitor)
    {
        foreach (var o in _operanda)
        {
            if (o.ChildExpression is not Literal)
            {
                return this;
            }
        }
        try
        {
            return Literal.MakeLiteral((IGroundedValue)EvaluateItem(visitor.StaticContext.MakeEarlyEvaluationContext())!, this);
        }
        catch (XPathException)
        {
            return this;
        }
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var m2 = new List<Expression>(_operanda.Length);
        foreach (var o in _operanda)
        {
            m2.Add(o.ChildExpression.Copy(rebindings));
        }
        var b2 = new SquareArrayConstructor(m2);
        ExpressionTool.CopyLocationInfo(this, b2);
        return b2;
    }

    /// <inheritdoc/>
    public sealed override IItemType ItemType
    {
        get
        {
            IItemType? contentType = null;
            var contentCardinality = StaticProperty.ExactlyOne;
            var th = Configuration.TypeHierarchy;
            foreach (var o in _operanda)
            {
                var e = o.ChildExpression;
                if (contentType is null)
                {
                    contentType = e.ItemType;
                    contentCardinality = e.Cardinality;
                }
                else
                {
                    contentType = SaxonType.GetCommonSuperType(contentType, e.ItemType, th);
                    contentCardinality = Value.Cardinality.Union(contentCardinality, e.Cardinality);
                }
            }
            contentType ??= ErrorType.Instance;
            return new ArrayItemType(SequenceType.MakeSequenceType(contentType, contentCardinality));
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Function;

    /// <inheritdoc/>
    protected sealed override int ComputeCardinality() => StaticProperty.ExactlyOne; // An array is an item!

    /// <inheritdoc/>
    public override string ToShortString() => Show(e => e.ToShortString());

    /// <inheritdoc/>
    public override string ToString() => Show(e => e.ToString()!);

    private string Show(Func<Expression, string> show) => _operanda.Length switch
    {
        0 => "[]",
        1 => "[" + show(_operanda[0].ChildExpression) + "]",
        2 => "[" + show(_operanda[0].ChildExpression) + ", " + show(_operanda[1].ChildExpression) + "]",
        _ => "[" + show(_operanda[0].ChildExpression) + ", ...]",
    };

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <summary>Notes that an array this expression made has been converted.</summary>
    public void Ping() => _numberOfConversions++;

    /// <summary>Makes an array of the given members.</summary>
    /// <param name="members">The members.</param>
    protected ArrayItem MakeArray(List<IGroundedValue> members)
    {
        if (_numberOfConversions > _numberOfCalls * 0.5)
        {
            // More than half the calls result in the array being converted...
            return new ImmutableArrayItem(members);
        }
        _numberOfCalls++;
        var result = new SimpleArrayItem(members);
        result.RequestNotification(this);
        return result;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SquareArrayConstructorElaborator();

    private sealed class SquareArrayConstructorElaborator : ItemElaborator
    {
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (SquareArrayConstructor)Expression;
            var eagerEvaluators = new List<ISequenceEvaluator>(expr._operanda.Length);
            foreach (var o in expr._operanda)
            {
                eagerEvaluators.Add(o.ChildExpression.MakeElaborator().Eagerly());
            }
            return context =>
            {
                var members = new List<IGroundedValue>(eagerEvaluators.Count);
                foreach (var e in eagerEvaluators)
                {
                    members.Add(e.Evaluate(context).Materialize());
                }
                return expr.MakeArray(members);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("arrayBlock", this);
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
