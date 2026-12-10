// Ported from net/sf/saxon/expr/Assignation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// An expression that binds a range variable and evaluates an action with it in scope: the base
/// of <c>let</c>, <c>for</c> and quantified (<c>some</c>, <c>every</c>) expressions.
/// </summary>
/// <remarks>
/// Not yet ported: XQuery Update checks (<c>checkForUpdatingSubexpressions</c>),
/// and <c>suppressValidation</c>.
/// </remarks>
public abstract class Assignation : Expression, ILocalBinding
{
    private static readonly OperandRole RepeatedActionRole = new(OperandRole.HigherOrder, OperandUsage.Transmission);

    private readonly Operand _sequenceOp;
    private readonly Operand _actionOp;

    private int _slotNumber = -999;
    private StructuredQName? _variableName;
    private SequenceType? _requiredType;
    private bool _indexedVariable;
    private bool _hasLoopingReference;
    private List<VariableReference>? _references;

    /// <summary>Creates the binding, with no sequence or action yet.</summary>
    protected Assignation()
    {
        _sequenceOp = new Operand(this, null, OperandRole.Navigate);
        _actionOp = new Operand(this, null, this is LetExpression ? OperandRole.SameFocusAction : RepeatedActionRole);
    }

    /// <summary>The operand for the sequence the variable is bound to.</summary>
    public Operand SequenceOp => _sequenceOp;

    /// <summary>The operand for the action.</summary>
    public Operand ActionOp => _actionOp;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(_sequenceOp, _actionOp);

    /// <summary>The variable's declared type.</summary>
    public SequenceType RequiredType
    {
        get => _requiredType ?? SequenceType.AnySequence;
        set => _requiredType = value;
    }

    /// <summary>The variable's name.</summary>
    public StructuredQName VariableQName
    {
        get => _variableName ?? throw new InvalidOperationException("The variable has no name");
        set => _variableName = value;
    }

    /// <summary>The variable's name (Java <c>getObjectName</c>).</summary>
    public override StructuredQName? ObjectName => _variableName;

    /// <summary>Sets the variable's name, or null.</summary>
    /// <param name="name">The name.</param>
    protected void SetObjectName(StructuredQName? name) => _variableName = name;

    /// <summary>The variable's declared type, or null if none was declared.</summary>
    protected SequenceType? DeclaredType
    {
        get => _requiredType;
        set => _requiredType = value;
    }

    /// <summary>Whether any reference to the variable is in a loop.</summary>
    protected bool HasLoopingReference
    {
        get => _hasLoopingReference;
        set => _hasLoopingReference = value;
    }

    /// <summary>The references to the variable, if known.</summary>
    protected List<VariableReference>? ReferenceList
    {
        get => _references;
        set => _references = value;
    }

    /// <summary>The variable's slot number in the stack frame.</summary>
    public int LocalSlotNumber
    {
        get => _slotNumber;
        protected set => _slotNumber = value;
    }

    /// <summary>The variable's slot number in the stack frame (Java <c>setSlotNumber</c>).</summary>
    public virtual int SlotNumber
    {
        get => _slotNumber;
        set => _slotNumber = value;
    }

    /// <summary>The number of slots the expression needs (2 for a <c>for</c> with a position variable).</summary>
    public virtual int RequiredSlots => 1;

    /// <inheritdoc/>
    public override int ComputeDependencies()
    {
        var d = base.ComputeDependencies() | StaticProperty.DependsOnOwnRangeVariables;
        if (!ExpressionTool.ContainsLocalVariableReference(this))
        {
            d &= ~StaticProperty.DependsOnLocalVariables;
        }
        return d;
    }

    /// <summary>The variable's value, from its slot (made grounded and stored back if it wasn't).</summary>
    /// <param name="context">The dynamic context.</param>
    public virtual ISequence EvaluateVariable(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var actual = context.EvaluateLocalVariable(_slotNumber)!;
        if (actual is not IGroundedValue)
        {
            actual = actual.Materialize();
            context.SetLocalVariable(_slotNumber, actual);
        }
        return actual;
    }

    /// <summary>False: a range variable is local.</summary>
    public bool IsGlobal => false;

    /// <summary>False: a range variable can't be assigned to.</summary>
    public bool IsAssignable => false;

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => Action.IsUpdatingExpression;

    /// <inheritdoc/>
    public override void SuppressValidation(int parentValidationMode) => Action.SuppressValidation(parentValidationMode);

    /// <summary>The action: the expression evaluated with the variable in scope.</summary>
    public Expression Action
    {
        get => _actionOp.ChildExpression;
        set => _actionOp.ChildExpression = value;
    }

    /// <summary>The expression the variable is bound to.</summary>
    public Expression Sequence
    {
        get => _sequenceOp.ChildExpression;
        set => _sequenceOp.ChildExpression = value;
    }

    /// <summary>The expression the variable is bound to, or null while it isn't set yet (the Java's getter gives null).</summary>
    public Expression? SequenceOrNull => _sequenceOp.ChildExpressionOrNull;

    /// <inheritdoc/>
    public override bool HasVariableBinding(IBinding binding) => ReferenceEquals(this, binding);

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        Action = Action.Unordered(retainAllNodes, forStreaming);
        return this;
    }

    /// <inheritdoc/>
    public override double Cost => Sequence.Cost + 5 * Action.Cost;

    /// <summary>The variable's display name (or a made-up one, if it has none).</summary>
    public string VariableName =>
        _variableName is null
            ? "zz:var" + ComputeHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture)
            : _variableName.DisplayName;

    /// <summary>The variable's name as an EQName (or a made-up one, if it has none).</summary>
    public string VariableEQName
    {
        get
        {
            if (_variableName is null)
            {
                return "Q{http://ns.saxonica.com/anonymous-var}var" +
                       ComputeHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            return _variableName.HasUri(NamespaceUri.Null) ? _variableName.LocalPart : _variableName.EQName;
        }
    }

    /// <summary>Tells the references to this variable within the action what is known about its value.</summary>
    /// <param name="type">The value's item type.</param>
    /// <param name="cardinality">Its cardinality.</param>
    /// <param name="constantValue">Its value, if constant.</param>
    /// <param name="properties">Its special properties.</param>
    /// <param name="currentExpression">The binding expression.</param>
    public static void RefineTypeInformation(IItemType type, int cardinality, IGroundedValue? constantValue, int properties,
                                      Assignation currentExpression)
    {
        if (currentExpression is null)
        {
            throw new ArgumentNullException(nameof(currentExpression));
        }
        ExpressionTool.ProcessExpressionTree(currentExpression.Action, null, (exp, _) =>
        {
            if (exp is VariableReference vr && ReferenceEquals(vr.Binding, currentExpression))
            {
                vr.RefineVariableType(type, cardinality, constantValue, properties);
            }
            return false;
        });
    }

    /// <summary>Records a reference to the variable.</summary>
    /// <param name="reference">The reference.</param>
    /// <param name="isLoopingReference">Whether it's in a loop.</param>
    public void AddReference(VariableReference reference, bool isLoopingReference)
    {
        _hasLoopingReference |= isLoopingReference;
        _references ??= [];
        foreach (var vr in _references)
        {
            if (ReferenceEquals(vr, reference))
            {
                return;
            }
        }
        _references.Add(reference);
    }

    /// <summary>
    /// Roughly how many times the variable is referenced: <see cref="FilterExpression.Filtered"/>
    /// if indexed, 10 if unknown or in a loop, otherwise the number of references.
    /// </summary>
    public int NominalReferenceCount =>
        _indexedVariable ? FilterExpression.Filtered
        : _references is null || _hasLoopingReference ? 10
        : _references.Count;

    /// <summary>Removes references no longer within this expression; returns whether any reference is in a loop.</summary>
    protected bool RemoveDeadReferences()
    {
        var inLoop = false;
        if (_references is not null)
        {
            for (var i = _references.Count - 1; i >= 0; i--)
            {
                var found = false;
                inLoop |= _references[i].IsInLoop;
                var parent = _references[i].ParentExpression;
                while (parent is not null)
                {
                    if (ReferenceEquals(parent, this))
                    {
                        found = true;
                        break;
                    }
                    parent = parent.ParentExpression;
                }
                if (!found)
                {
                    _references.RemoveAt(i);
                }
            }
        }
        return inLoop;
    }

    /// <summary>Rebuilds the reference list.</summary>
    protected void VerifyReferences() => RebuildReferenceList(false);

    /// <summary>
    /// Rebuilds the list of references by searching the action (giving up, and leaving the list
    /// unknown, after 500 expressions unless forced).
    /// </summary>
    /// <param name="force">Whether to search however big the action is.</param>
    public void RebuildReferenceList(bool force)
    {
        int[] results = [0, force ? int.MaxValue : 500];
        var list = new List<VariableReference>();
        CountReferences(this, Action, list, results);
        _references = results[1] <= 0 ? null : list;
    }

    private static void CountReferences(IBinding binding, Expression exp, List<VariableReference> references, int[] results)
    {
        if (exp is LocalVariableReference reference)
        {
            if (ReferenceEquals(reference.Binding, binding))
            {
                reference.RecomputeInLoop();
                results[0] += reference.IsInLoop ? 10 : 1;
                references.Add(reference);
            }
        }
        else if ((exp.Dependencies & StaticProperty.DependsOnLocalVariables) != 0)
        {
            if (--results[1] <= 0)
            {
                results[0] = 100;
                results[1] = 0;
            }
            else
            {
                foreach (var o in exp.Operands())
                {
                    CountReferences(binding, o.ChildExpression, references, results);
                }
            }
        }
    }

    /// <summary>Whether the variable is used in a filter that would benefit from an index.</summary>
    public bool IsIndexedVariable
    {
        get => _indexedVariable;
        protected set => _indexedVariable = value;
    }

    /// <summary>Marks the variable as used in a filter that would benefit from an index.</summary>
    public void SetIndexedVariable() => _indexedVariable = true;

    /// <summary>
    /// Replaces every reference to the variable in the action with a copy of an expression
    /// (variable inlining, for the optimizer).
    /// </summary>
    /// <param name="seq">The expression to put in place of the references.</param>
    /// <returns>Whether any reference was replaced.</returns>
    public bool ReplaceVariable(Expression seq)
    {
        var done = ExpressionTool.InlineVariableReferences(Action, this, seq);
        if (done && IsIndexedVariable && seq is VariableReference vr && vr.Binding is Assignation newBinding)
        {
            newBinding.SetIndexedVariable();
        }
        return done;
    }
}
