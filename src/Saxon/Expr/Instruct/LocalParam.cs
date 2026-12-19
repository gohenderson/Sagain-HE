// Ported from net/sf/saxon/expr/instruct/LocalParam.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The compiled form of an <c>xsl:param</c> in a template: when evaluated, it takes the value
/// passed to the template for the parameter, or else evaluates the default, and puts it in the
/// parameter's slot of the stack frame.
/// </summary>
/// <remarks>A parameter used in an indexed filter (a reference count of
/// <see cref="FilterExpression.Filtered"/>) is evaluated eagerly, as the Java's
/// <c>IndexedVariableEvaluator</c> (Saxon-EE's indexing) isn't ported.</remarks>
internal sealed class LocalParam : Instruction, ILocalBinding
{
    private const int Required = 4;
    private const int Tunnel = 8;
    private const int ImplicitlyRequired = 16; // required because the default isn't a valid instance of the type

    private Operand? _conversionOp;
    private Operand? _selectOp;
    private int _properties;
    private int _referenceCount = 10;

    /// <summary>Creates a parameter.</summary>
    public LocalParam()
    {
    }

    /// <summary>The expression giving the default value, or null.</summary>
    public Expression? SelectExpression
    {
        get => _selectOp?.ChildExpression;
        set
        {
            if (value is null)
            {
                _selectOp = null;
            }
            else if (_selectOp is null)
            {
                _selectOp = new Operand(this, value, OperandRole.Navigate);
            }
            else
            {
                _selectOp.ChildExpression = value;
            }
        }
    }

    /// <inheritdoc/>
    public SequenceType RequiredType { get; set; } = null!;

    /// <summary>Whether the parameter is required (<c>required="yes"</c>).</summary>
    public bool IsRequiredParam
    {
        get => (_properties & Required) != 0;
        set => _properties = value ? _properties | Required : _properties & ~Required;
    }

    /// <summary>Whether the parameter is required because its default value isn't a valid
    /// instance of its required type.</summary>
    public bool IsImplicitlyRequiredParam
    {
        get => (_properties & ImplicitlyRequired) != 0;
        set => _properties = value ? _properties | ImplicitlyRequired : _properties & ~ImplicitlyRequired;
    }

    /// <summary>Whether it's a tunnel parameter.</summary>
    public bool IsTunnelParam
    {
        get => (_properties & Tunnel) != 0;
        set => _properties = value ? _properties | Tunnel : _properties & ~Tunnel;
    }

    /// <summary>Sets roughly how many times the parameter is referenced.</summary>
    /// <param name="refCount">The reference count.</param>
    public void SetReferenceCount(int refCount) => _referenceCount = refCount;

    /// <inheritdoc/>
    public override int Cardinality => StaticProperty.Empty;

    /// <inheritdoc/>
    public bool IsAssignable => false;

    /// <inheritdoc/>
    public bool IsGlobal => false;

    /// <inheritdoc/>
    public int LocalSlotNumber => SlotNumber;

    /// <summary>The parameter's slot in the stack frame.</summary>
    public int SlotNumber { get; set; } = -999;

    /// <inheritdoc/>
    public StructuredQName VariableQName { get; set; } = null!;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var e2 = base.TypeCheck(visitor, contextInfo);
        if (e2 != this)
        {
            return e2;
        }
        CheckAgainstRequiredType(visitor);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var p2 = new LocalParam();
        ExpressionTool.CopyLocationInfo(this, p2);
        if (Conversion is not null)
        {
            p2.Conversion = Conversion.Copy(rebindings);
        }
        p2._properties = _properties;
        if (SelectExpression is not null)
        {
            p2.SelectExpression = SelectExpression.Copy(rebindings);
        }
        p2.VariableQName = VariableQName;
        p2.RequiredType = RequiredType;
        p2.SlotNumber = SlotNumber;
        p2._referenceCount = _referenceCount;
        return p2;
    }

    /// <inheritdoc/>
    public void AddReference(VariableReference reference, bool isLoopingReference)
    {
    }

    /// <summary>Checks the default value against the required type, statically.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <remarks>As in the Java, the checked expression isn't kept: the conversion of the value
    /// is done by <see cref="Conversion"/>, and this only reports a static type error.</remarks>
    public void CheckAgainstRequiredType(ExpressionVisitor visitor)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var select = SelectExpression;
        if (RequiredType is not null && select is not null)
        {
            _ = visitor.Configuration.GetTypeChecker(false).StaticTypeCheck(select, RequiredType,
                () => new RoleDiagnostic(RoleDiagnostic.Variable, VariableQName.DisplayName, 0), visitor);
        }
    }

    /// <summary>The expression that converts a supplied value to the required type, or null.</summary>
    public Expression? Conversion
    {
        get => _conversionOp?.ChildExpression;
        set
        {
            if (value is null)
            {
                _conversionOp = null;
            }
            else
            {
                _conversionOp ??= new Operand(this, value, OperandRole.SingleAtomic);
            }
        }
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslParam;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandSparseList(_selectOp, _conversionOp);

    /// <inheritdoc/>
    public ISequence EvaluateVariable(IXPathContext context) =>
        (context ?? throw new ArgumentNullException(nameof(context))).EvaluateLocalVariable(SlotNumber)!;

    /// <summary>Whether two parameters have the same name, type and tunnel property.</summary>
    /// <param name="other">The other parameter.</param>
    /// <returns>True if they are compatible.</returns>
    public bool IsCompatible(LocalParam other) =>
        VariableQName.Equals((other ?? throw new ArgumentNullException(nameof(other))).VariableQName) &&
        RequiredType.Equals(other.RequiredType) &&
        IsTunnelParam == other.IsTunnelParam;

    /// <inheritdoc/>
    public override bool IsLiftable(bool forStreaming) => false;

    /// <inheritdoc/>
    public override bool HasVariableBinding(IBinding binding) => this == binding;

    /// <inheritdoc/>
    public override IItemType ItemType => ErrorType.Instance;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => StaticProperty.HasSideEffects;

    /// <inheritdoc/>
    public override bool MayCreateNewNodes => false;

    /// <inheritdoc/>
    public override string ExpressionName => "param";

    /// <inheritdoc/>
    public override string ToShortString() => "$" + VariableQName.DisplayName;

    /// <inheritdoc/>
    public void SetIndexedVariable()
    {
    }

    /// <inheritdoc/>
    public bool IsIndexedVariable => false;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LocalParamElaborator();

    /// <summary>Elaborates a parameter: a push function that sets the parameter's slot.</summary>
    internal sealed class LocalParamElaborator : PushElaborator
    {
        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (LocalParam)Expression;
            ISequenceEvaluator? selectEvaluator;
            var select = expr.SelectExpression;
            if (select is null)
            {
                selectEvaluator = null;
            }
            else if (expr._referenceCount == FilterExpression.Filtered)
            {
                selectEvaluator = select.MakeElaborator().Eagerly();
            }
            else
            {
                selectEvaluator = LearningEvaluator.MakeLearningEvaluator(select, select.MakeElaborator().Lazily(true, false));
            }
            var conversionEval = expr.Conversion?.MakeElaborator().Eagerly();
            return (output, context) =>
            {
                var wasSupplied = context.UseLocalParameter(expr.VariableQName, expr.SlotNumber, expr.IsTunnelParam);
                switch (wasSupplied)
                {
                    case ParameterSet.SuppliedAndChecked:
                        // No action needed
                        break;
                    case ParameterSet.Supplied:
                        // A value was supplied: convert it if necessary
                        if (conversionEval is not null)
                        {
                            context.SetLocalVariable(expr.SlotNumber, conversionEval.Evaluate(context));
                        }
                        break;
                    case ParameterSet.NotSupplied:
                        // No value was supplied: use the default
                        if (expr.IsRequiredParam || expr.IsImplicitlyRequiredParam)
                        {
                            var name = "$" + expr.VariableQName.DisplayName;
                            var suppliedAsTunnel = context.UseLocalParameter(expr.VariableQName, expr.SlotNumber, !expr.IsTunnelParam);
                            var message = "No value supplied for required parameter " + name;
                            if (expr.IsImplicitlyRequiredParam)
                            {
                                message += ". A value is required because " +
                                    "the default value is not a valid instance of the required type";
                            }
                            if (suppliedAsTunnel != ParameterSet.NotSupplied)
                            {
                                message += expr.IsTunnelParam
                                    ? ". A non-tunnel parameter with this name was supplied, but a tunnel parameter is required"
                                    : ". A tunnel parameter with this name was supplied, but a non-tunnel parameter is required";
                            }
                            throw new Trans.XPathException(message).WithXPathContext(context).WithErrorCode("XTDE0700");
                        }
                        if (selectEvaluator is null)
                        {
                            throw new InvalidOperationException("Internal error: No select expression");
                        }
                        var savedOutputState = context.TemporaryOutputState;
                        context.TemporaryOutputState = StandardNames.XslWithParam;
                        var result = selectEvaluator.Evaluate(context);
                        context.SetLocalVariable(expr.SlotNumber, result);
                        context.TemporaryOutputState = savedOutputState;
                        break;
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("param", this);
        output.EmitAttribute("name", VariableQName);
        output.EmitAttribute("slot", SlotNumber);
        var flags = "";
        if (IsTunnelParam)
        {
            flags += "t";
        }
        if (IsRequiredParam)
        {
            flags += "r";
        }
        if (IsImplicitlyRequiredParam)
        {
            flags += "i";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        if (!ReferenceEquals(RequiredType, SequenceType.AnySequence))
        {
            output.EmitAttribute("as", RequiredType.ToAlphaCode());
        }
        if (SelectExpression is not null)
        {
            output.SetChildRole("select");
            SelectExpression.Export(output);
        }
        if (Conversion is { } conversion)
        {
            output.SetChildRole("conversion");
            conversion.Export(output);
        }
        output.EndElement();
    }
}
