// Ported from net/sf/saxon/style/XSLGlobalVariable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>A global <c>xsl:variable</c> declaration (and the base of global <c>xsl:param</c>).</summary>
/// <remarks>Not ported: the code injector used for tracing.</remarks>
internal class XSLGlobalVariable : StyleElement, IStylesheetComponent
{
    private SlotManager? _slotManager;
    private int _state;

    /// <summary>Makes the element.</summary>
    public XSLGlobalVariable()
    {
        SourceBinding = new SourceBinding(this);
        SourceBinding.SetProperty(SourceBinding.BindingProperty.Global, true);
    }

    /// <summary>The binding the declaration makes.</summary>
    public SourceBinding SourceBinding { get; }

    /// <summary>The variable's name.</summary>
    public StructuredQName VariableQName => SourceBinding.VariableQName;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <summary>Whether the variable is global (it always is, unless misplaced).</summary>
    public bool IsGlobal => IsTopLevel;

    /// <inheritdoc/>
    public override void PostValidate() => SourceBinding.PostValidate();

    /// <summary>The compiled variable, once made.</summary>
    public GlobalVariable? CompiledVariable { get; protected set; }

    /// <summary>The attributes the declaration may have.</summary>
    protected virtual SourceBinding.BindingProperty PermittedAttributes =>
        SourceBinding.BindingProperty.Assignable | SourceBinding.BindingProperty.Select |
        SourceBinding.BindingProperty.As | SourceBinding.BindingProperty.Static |
        SourceBinding.BindingProperty.Visibility;

    /// <summary>
    /// Whether the declaration is overridden by another with higher import precedence, so that it
    /// isn't compiled.
    /// </summary>
    public bool IsRedundant { get; set; }

    /// <inheritdoc/>
    public Actor? Actor
    {
        get
        {
            var gv = CompiledVariable;
            if (gv is null)
            {
                gv = this is XSLGlobalParam ? new GlobalParam() : new GlobalVariable();
                gv.PackageData = Compilation.PackageData;
                gv.ObtainDeclaringComponent(this);
                gv.RequiredType = SourceBinding.DeclaredType ?? SequenceType.AnySequence;
                gv.DeclaredVisibility = DeclaredVisibility;
                gv.VariableQName = SourceBinding.VariableQName;
                gv.SystemId = SystemId;
                gv.LineNumber = LineNumber;
                gv.ColumnNumber = ColumnNumber;
                var rsc = MakeRetainedStaticContext();
                gv.RetainedStaticContext = rsc;
                gv.Body?.SetRetainedStaticContext(rsc);
                CompiledVariable = gv;
            }
            return gv;
        }
    }

    /// <inheritdoc/>
    public SymbolicName? SymbolicName => new(StandardNames.XslVariable, VariableQName);

    /// <inheritdoc/>
    public void CheckCompatibility(Component component)
    {
        if (component is null)
        {
            throw new ArgumentNullException(nameof(component));
        }
        var st1 = SourceBinding.DeclaredType ?? SequenceType.AnySequence;
        var other = (GlobalVariable)component.Actor;
        var relation = Subsumption.SequenceTypeRelationship(st1, other.RequiredType);
        if (relation != Affinity.SameType)
        {
            CompileError(
                "The declared type of the overriding variable $" + VariableQName.DisplayName +
                " is different from that of the overridden variable",
                "XTSE3070");
        }
    }

    /// <inheritdoc/>
    public override SourceBinding? GetBindingInformation(StructuredQName name) =>
        name == SourceBinding.VariableQName ? SourceBinding : null;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        if (_state == 2)
        {
            return;
        }
        if (_state == 1)
        {
            CompileError("Circular reference to variable", "XTDE0640");
        }
        _state = 1;
        SourceBinding.PrepareAttributes(PermittedAttributes);
        ObjectName = SourceBinding.VariableQName;
        _state = 2;
    }

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        top.IndexVariableDeclaration(decl);
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _slotManager = new SlotManager();
        SourceBinding.Validate();
    }

    /// <summary>Whether the variable is assignable (<c>saxon:assignable</c>).</summary>
    public bool IsAssignable => SourceBinding.HasProperty(SourceBinding.BindingProperty.Assignable);

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    public override bool IsInstruction => false;

    /// <summary>The variable's type: declared or inferred.</summary>
    public SequenceType? RequiredType => SourceBinding.GetInferredType(true);

    /// <inheritdoc/>
    public override void FixupReferences()
    {
        SourceBinding.FixupReferences(CompiledVariable);
        base.FixupReferences();
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        if (IsRedundant)
        {
            return;
        }
        SourceBinding.HandleSequenceConstructor(compilation, decl);
        var inst = CompiledVariable;
        if (inst is null)
        {
            inst = new GlobalVariable { PackageData = Compilation.PackageData };
            inst.ObtainDeclaringComponent(this);
            inst.VariableQName = SourceBinding.VariableQName;
        }
        if (SourceBinding.IsStatic)
        {
            inst.IsStatic = true;
            var value = compilation.GetStaticVariable(SourceBinding.VariableQName)
                        ?? throw new InvalidOperationException("No value for static variable $" + VariableQName.DisplayName);
            Expression select = Literal.MakeLiteral(value);
            select.SetRetainedStaticContext(MakeRetainedStaticContext());
            inst.Body = select;
        }
        else
        {
            var select = SourceBinding.SelectExpression;
            inst.Body = select;
            if (compilation.CompilerInfo.CodeInjector is { } injector && select is not null)
            {
                // select==null happens when the variable is abstract: bug 6378
                injector.Process(inst);
            }
        }
        inst.RetainedStaticContext = MakeRetainedStaticContext();
        InitializeBinding(inst);
        inst.IsAssignable = IsAssignable;
        inst.RequiredType = RequiredType!;
        SourceBinding.FixupBinding(inst);
        CompiledVariable = inst;
        var overridden = GetOverriddenComponent();
        if (overridden is not null)
        {
            CheckCompatibility(overridden);
        }
    }

    /// <summary>Type-checks the variable's value and allocates slots for its local variables.</summary>
    /// <param name="var">The compiled variable.</param>
    protected void InitializeBinding(GlobalVariable var)
    {
        if (var is null)
        {
            throw new ArgumentNullException(nameof(var));
        }
        var select = var.Body;
        var exp2 = select;
        if (exp2 is not null)
        {
            try
            {
                var visitor = MakeExpressionVisitor();
                var gcr = PackageData.ContextItemRequirements;
                var cisi = gcr is null
                    ? Configuration.DefaultContextItemStaticInfo
                    : gcr.MakeGlobalContextInfo(Configuration);
                exp2 = select!.Simplify().TypeCheck(visitor, cisi);
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
            SetInstructionLocation(this, exp2!);
            AllocateLocalSlots(exp2!);
        }
        if (_slotManager is not null && _slotManager.NumberOfVariables > 0)
        {
            var.SetContainsLocals(_slotManager);
        }
        if (exp2 != select)
        {
            var.Body = exp2;
        }
    }

    /// <inheritdoc/>
    public SlotManager? SlotManager => _slotManager;

    /// <inheritdoc/>
    public void Optimize(ComponentDeclaration declaration)
    {
        if (IsRedundant || CompiledVariable?.Body is null)
        {
            return;
        }
        var exp2 = CompiledVariable.Body;
        var visitor = MakeExpressionVisitor();
        exp2 = ExpressionTool.OptimizeComponentBody(
            exp2, Compilation, visitor,
            Configuration.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional), false);
        AllocateLocalSlots(exp2);
        if (_slotManager is not null && _slotManager.NumberOfVariables > 0)
        {
            CompiledVariable.SetContainsLocals(_slotManager);
        }
        if (exp2 != CompiledVariable.Body)
        {
            CompiledVariable.Body = exp2;
        }
    }
}
