// Ported from net/sf/saxon/expr/VariableReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A reference to a variable (<c>$x</c>): its binding is fixed up once known, and the reference
/// learns what it can about the variable's value (its type, or the value itself if it's a constant).
/// </summary>
/// <remarks>
/// Not ported yet: push evaluation.
/// </remarks>
internal abstract class VariableReference : Expression, IBindingReference
{
    /// <summary>The binding: null until fixed up, and again once the reference is replaced by a literal.</summary>
    private IBinding? _binding;

    /// <summary>The static type, if known better than the binding's declared type.</summary>
    private SequenceType? _staticType;

    /// <summary>The variable's value, if it's a constant.</summary>
    private IGroundedValue? _constantValue;

    private StructuredQName _variableName;

    /// <summary>A reference to a variable not bound yet.</summary>
    /// <param name="name">The variable's name.</param>
    protected VariableReference(StructuredQName name)
    {
        _variableName = name ?? throw new ArgumentNullException(nameof(name));
    }

    /// <summary>A reference to a binding.</summary>
    /// <param name="binding">The binding.</param>
    protected VariableReference(IBinding binding)
    {
        if (binding is null)
        {
            throw new ArgumentNullException(nameof(binding));
        }
        _variableName = binding.VariableQName;
        Fixup(binding);
    }

    /// <summary>The variable's name.</summary>
    public StructuredQName VariableName
    {
        get => _variableName;
        set => _variableName = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <inheritdoc/>
    public override int NetCost => 0;

    /// <summary>Copies another reference's state into this one (Java <c>copyFrom</c>).</summary>
    /// <param name="reference">The other reference.</param>
    protected void CopyFrom(VariableReference reference)
    {
        if (reference is null)
        {
            throw new ArgumentNullException(nameof(reference));
        }
        _binding = reference._binding;
        _staticType = reference._staticType;
        _constantValue = reference._constantValue;
        _variableName = reference._variableName;
        IsFlattened = reference.IsFlattened;
        IsInLoop = reference.IsInLoop;
        IsFiltered = reference.IsFiltered;
        ExpressionTool.CopyLocationInfo(reference, this);
    }

    /// <inheritdoc/>
    public void SetStaticType(SequenceType? type, IGroundedValue? constantValue, int properties)
    {
        type ??= SequenceType.AnySequence;
        _staticType = type;
        _constantValue = constantValue;
        var dependencies = Dependencies;
        StoredStaticProperties = (properties & ~StaticProperty.ContextDocumentNodeset
                                       & ~StaticProperty.AllNodesNewlyCreated) |
                           StaticProperty.NoNodesNewlyCreated |
                           type.Cardinality |
                           dependencies;
    }

    /// <inheritdoc/>
    public override void SetFlattened(bool flattened) => IsFlattened = flattened;

    /// <summary>Whether the value will be flattened.</summary>
    public bool IsFlattened { get; private set; }

    /// <inheritdoc/>
    public override void SetFiltered(bool filtered) => IsFiltered = filtered;

    /// <summary>Whether the value will be filtered.</summary>
    public bool IsFiltered { get; private set; }

    /// <summary>Whether the reference is in a loop relative to its binding.</summary>
    public bool IsInLoop { get; set; }

    /// <summary>
    /// Replaces the reference by its value if that's a constant; otherwise records the
    /// reference with its binding.
    /// </summary>
    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (_constantValue is not null)
        {
            _binding = null;
            return Literal.MakeLiteral(_constantValue, this);
        }
        if (_binding is not null)
        {
            RecomputeInLoop();
            _binding.AddReference(this, IsInLoop);
        }
        return this;
    }

    /// <summary>The expression that binds the variable.</summary>
    /// <remarks>XSLT's local parameters, which the Java treats specially here, aren't ported.</remarks>
    public override Expression? ScopingExpression
    {
        get
        {
            if (_binding is Expression bindingExpression)
            {
                if (_binding is Instruct.LocalParam lp && lp.ParentExpression is Instruct.LocalParamBlock block)
                {
                    return block.ParentExpression;
                }
                return bindingExpression;
            }
            var parent = ParentExpression;
            while (parent is not null)
            {
                if (_binding is not null && parent.HasVariableBinding(_binding))
                {
                    return parent;
                }
                parent = parent.ParentExpression;
            }
            return null;
        }
    }

    /// <summary>Works out again whether the reference is in a loop relative to its binding.</summary>
    public void RecomputeInLoop() => IsInLoop = ExpressionTool.IsLoopingReference(this, _binding);

    /// <summary>Replaces the reference by the variable's value if that's a literal or a constant.</summary>
    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (_binding is LetExpression let && let.Sequence is Literal && !let.IsIndexedVariable)
        {
            var val = let.Sequence;
            Optimizer.Trace(visitor.Configuration, "Replaced variable " + DisplayName + " by its value", val);
            _binding = null;
            return val.Copy(new RebindingMap());
        }
        if (_constantValue is not null)
        {
            _binding = null;
            var result = Literal.MakeLiteral(_constantValue, this);
            ExpressionTool.CopyLocationInfo(this, result);
            Optimizer.Trace(visitor.Configuration, "Replaced variable " + DisplayName + " by its value", result);
            return result;
        }
        if (_binding is Instruct.GlobalParam { IsStatic: true, Body: Literal select })
        {
            _binding = null;
            Optimizer.Trace(visitor.Configuration, "Replaced static parameter " + DisplayName + " by its value", select);
            return select.Copy(new RebindingMap());
        }
        return this;
    }

    /// <inheritdoc/>
    public void Fixup(IBinding binding)
    {
        var indexed = _binding is ILocalBinding { IsIndexedVariable: true };
        _binding = binding;
        if (indexed && binding is ILocalBinding lb)
        {
            lb.SetIndexedVariable();
        }
        ResetLocalStaticProperties();
    }

    /// <summary>Narrows the static type, given more information about the variable's value.</summary>
    /// <param name="type">The value's item type.</param>
    /// <param name="cardinality">The value's cardinality.</param>
    /// <param name="constantValue">The value, if it's a constant, or null.</param>
    /// <param name="properties">The value's static properties.</param>
    public void RefineVariableType(IItemType type, int cardinality, IGroundedValue? constantValue, int properties)
    {
        var th = Configuration.TypeHierarchy;
        var oldItemType = ItemType;
        var newItemType = oldItemType;
        if (th.IsSubType(type, oldItemType))
        {
            newItemType = type;
        }
        if (oldItemType is INodeTest && type is IAtomicType)
        {
            newItemType = type;
        }
        var newcard = cardinality & Cardinality;
        if (ReferenceEquals(newItemType, ErrorType.Instance))
        {
            newcard = StaticProperty.AllowsZeroOrMore;
        }
        else if (newcard == 0)
        {
            newcard = Cardinality;
        }
        SetStaticType(SequenceType.MakeSequenceType(newItemType, newcard), constantValue, properties);
    }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            if (_staticType is null || ReferenceEquals(_staticType.PrimaryType, AnyItemType.Instance))
            {
                var st = _binding?.RequiredType;
                return st is not null ? st.PrimaryType : AnyItemType.Instance;
            }
            return _staticType.PrimaryType;
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        if (_binding is not null)
        {
            if (_binding.IsGlobal ||
                _binding is Instruct.LocalParam ||
                (_binding is LetExpression let && let.IsInstruction) ||
                _binding is Flwor.LocalVariableBinding)
            {
                var st = _binding.RequiredType;
                return st is not null ? st.PrimaryType.UType : UType.Any;
            }
            if (_binding is Assignation a)
            {
                return a.Sequence.GetStaticUType(contextItemType);
            }
        }
        return UType.Any;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        if (_staticType is not null)
        {
            return _staticType.Cardinality;
        }
        return _binding switch
        {
            null => StaticProperty.AllowsZeroOrMore,
            LetExpression => _binding.RequiredType.Cardinality,
            Assignation => StaticProperty.ExactlyOne,
            _ => _binding.RequiredType?.Cardinality ?? StaticProperty.AllowsZeroOrMore,
        };
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties();
        if (_binding is null || !_binding.IsAssignable)
        {
            p |= StaticProperty.NoNodesNewlyCreated;
        }
        if (_binding is Assignation a && a.SequenceOrNull is { } exp)
        {
            p |= exp.SpecialProperties & StaticProperty.NotUntypedAtomic;
        }
        if (_staticType is not null &&
            !Value.Cardinality.AllowsMany(_staticType.Cardinality) &&
            _staticType.PrimaryType is INodeTest)
        {
            p |= StaticProperty.SingleDocumentNodeset;
        }
        return p & ~StaticProperty.AllNodesNewlyCreated;
    }

    /// <summary>False: a variable reference is never evaluated lazily (the variable may be).</summary>
    public override bool SupportsLazyEvaluation() => false;

    /// <summary>Whether two references are to the same (known) binding.</summary>
    /// <param name="other">The other expression.</param>
    protected override bool EqualsExpression(Expression other) =>
        other is VariableReference reference && _binding is not null && ReferenceEquals(_binding, reference._binding);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => _binding is null ? 73619830 : _binding.GetHashCode();

    /// <inheritdoc/>
    public override int IntrinsicDependencies
    {
        get
        {
            var d = 0;
            if (_binding is null)
            {
                d |= StaticProperty.DependsOnLocalVariables |
                     StaticProperty.DependsOnAssignableGlobals |
                     StaticProperty.DependsOnRuntimeEnvironment;
            }
            else if (_binding.IsGlobal)
            {
                if (_binding.IsAssignable)
                {
                    d |= StaticProperty.DependsOnAssignableGlobals;
                }
                if (_binding is Instruct.GlobalParam)
                {
                    d |= StaticProperty.DependsOnRuntimeEnvironment;
                }
            }
            else
            {
                d |= StaticProperty.DependsOnLocalVariables;
            }
            return d;
        }
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() =>
        (Value.Cardinality.AllowsMany(Cardinality) ? 0 : EvaluateMethod) | IterateMethod | ProcessMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        try
        {
            return EvaluateVariable(context).Iterate();
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(Location)))
        {
            throw;
        }
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        try
        {
            return EvaluateVariable(context).Head();
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(Location).MaybeWithContext(context)))
        {
            throw;
        }
    }

    /// <summary>The variable's value.</summary>
    /// <param name="c">The dynamic context.</param>
    /// <exception cref="InvalidOperationException">The reference hasn't been fixed up.</exception>
    public virtual ISequence EvaluateVariable(IXPathContext c)
    {
        if (_binding is null)
        {
            throw new InvalidOperationException("Variable $" + _variableName.DisplayName + " has not been fixed up");
        }
        return _binding.EvaluateVariable(c);
    }

    /// <summary>The binding, or null if not fixed up.</summary>
    public IBinding? Binding
    {
        get => _binding;
        protected set => _binding = value;
    }

    /// <summary>The variable's name as written (with its prefix).</summary>
    public string DisplayName => _binding is not null ? _binding.VariableQName.DisplayName : _variableName.DisplayName;

    /// <summary>The variable's name as an EQName (or a local name, in no namespace).</summary>
    public string EQName
    {
        get
        {
            if (_binding is not null)
            {
                var q = _binding.VariableQName;
                return q.HasUri(NamespaceUri.Null) ? q.LocalPart : q.EQName;
            }
            return _variableName.EQName;
        }
    }

    /// <summary>The reference, as <c>$name</c>.</summary>
    public override string ToString() => "$" + EQName;

    /// <inheritdoc/>
    public override string ToShortString() => "$" + DisplayName;

    /// <inheritdoc/>
    public override string ExpressionName => "varRef";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("varRef", this);
        output.EmitAttribute("name", VariableName);
        if (_binding is ILocalBinding local)
        {
            output.EmitAttribute("slot", local.LocalSlotNumber);
        }
        output.EndElement();
    }
}
