// Ported from net/sf/saxon/expr/instruct/GlobalVariable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Query;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// A global variable: in XQuery, a variable declared in the prolog (and, as
/// <see cref="GlobalParam"/>, an external variable). Its value is worked out the first time
/// it's referenced, and kept in the controller's <see cref="Bindery"/>.
/// </summary>
/// <remarks>
/// XSLT's components (the declaring component, visibility, the current component and the
/// target component of a reference) come with XSLT: here the target is always the variable
/// itself. Not ported: indexed variables' index (the optimizer's <c>makeIndexedValue</c>,
/// Saxon-EE) and tracing properties. The Java's
/// <c>IndexedStack</c> of the variables and functions being checked for cycles is a
/// <see cref="List{T}"/>. Where the Java stores a <c>Bindery.FailureValue</c> as the value
/// of a variable whose evaluation failed, the port records the error with
/// <see cref="Bindery.SetFailure"/>, and both ways of evaluating the variable rethrow it.
/// </remarks>
internal class GlobalVariable : Actor, IBinding, IDeclaration, IContextOriginator, Trace.ITraceableComponent
{
    private const int UnusedSlot = -9234;

    /// <summary>The references to the variable (in XQuery; some may be detached from the tree).</summary>
    protected List<IBindingReference> References { get; } = new(10);

    private SequenceType _requiredType = SequenceType.AnySequence;
    private int _binderySlotNumber;

    /// <summary>Sets the initializing expression and the name.</summary>
    /// <param name="select">The expression, or null (for an external variable with no default).</param>
    /// <param name="qName">The name.</param>
    public void Init(Expression? select, StructuredQName qName)
    {
        VariableQName = qName;
        Body = select;
    }

    /// <inheritdoc/>
    public override SymbolicName SymbolicName => new(StandardNames.XslVariable, VariableQName);

    /// <summary>Whether the variable is declared static (XSLT).</summary>
    public bool IsStatic { get; set; }

    /// <inheritdoc/>
    public SequenceType RequiredType
    {
        get => _requiredType;
        set => _requiredType = value ?? throw new ArgumentNullException(nameof(value));
    }

    private Configuration Configuration => PackageData!.Configuration;

    /// <summary>The variable this one was copied from, if any.</summary>
    public GlobalVariable? OriginalVariable { get; set; }

    /// <summary>The variable this one was first copied from (or itself).</summary>
    public GlobalVariable UltimateOriginalVariable => OriginalVariable is null ? this : OriginalVariable.UltimateOriginalVariable;

    /// <summary>Whether the variable is never used (so it has no slot in the bindery).</summary>
    public bool IsUnused
    {
        get => _binderySlotNumber == UnusedSlot;
        set
        {
            if (value)
            {
                _binderySlotNumber = UnusedSlot;
            }
        }
    }

    /// <summary>Whether the variable is private.</summary>
    public bool IsPrivate { get; set; }

    /// <inheritdoc/>
    public bool IsAssignable { get; set; }

    /// <summary>The name, as an object's name.</summary>
    public StructuredQName ObjectName => VariableQName;

    StructuredQName? Trace.ITraceable.ObjectName => VariableQName;

    /// <summary>"xsl:variable", for traces.</summary>
    public override string TracingTag => "xsl:variable";

    /// <summary>Gives a trace listener the variable's name.</summary>
    /// <param name="consumer">Takes each property.</param>
    public void GatherProperties(Action<string, object?> consumer) =>
        (consumer ?? throw new ArgumentNullException(nameof(consumer)))("name", VariableQName);

    /// <summary>Whether the variable's value is to be indexed (Saxon-EE).</summary>
    public bool IsIndexedVariable { get; private set; }

    /// <summary>Marks the variable's value as one to index (Saxon-EE).</summary>
    public void SetIndexedVariable() => IsIndexedVariable = true;

    /// <summary>Records the layout of the local variables the initializing expression declares.</summary>
    /// <param name="map">The layout.</param>
    public void SetContainsLocals(SlotManager map) => StackFrameMap = map;

    /// <inheritdoc/>
    public bool IsGlobal => true;

    /// <summary>Registers a reference to the variable.</summary>
    /// <param name="reference">The reference.</param>
    public void RegisterReference(IBindingReference reference) => References.Add(reference);

    /// <summary>The references to the variable.</summary>
    public IEnumerable<IBindingReference> IterateReferences() => References;

    /// <summary>The number of references to the variable.</summary>
    public int CountReferences() => References.Count;

    /// <summary>The variable's slot in the bindery.</summary>
    public int BinderySlotNumber
    {
        get => _binderySlotNumber;
        set
        {
            if (!IsUnused)
            {
                _binderySlotNumber = value;
            }
        }
    }

    /// <summary>Whether a value must be supplied for the parameter (one with no default).</summary>
    public bool IsRequiredParam { get; set; }

    /// <summary>
    /// Compiles the variable: gives it its slot, and tells each reference the variable's type
    /// (and value, if it's a constant of the declared type).
    /// </summary>
    /// <param name="exec">The executable.</param>
    /// <param name="slot">The slot in the bindery.</param>
    public virtual void Compile(Executable exec, int slot)
    {
        var th = Configuration.TypeHierarchy;
        BinderySlotNumber = slot;
        if (this is GlobalParam)
        {
            IsRequiredParam = Body is null;
        }
        var type = RequiredType;
        foreach (var reference in References)
        {
            reference.Fixup(this);
            IGroundedValue? constantValue = null;
            var properties = 0;
            var select = Body;
            if (select is Literal literal && this is not GlobalParam)
            {
                // The constant hasn't been type-checked yet, which could change it (by numeric
                // promotion, say), so this is only a quick check. See test bug64.
                var relation = th.Relationship(select.ItemType, type.PrimaryType);
                if (relation is Affinity.SameType or Affinity.SubsumedBy)
                {
                    constantValue = literal.GroundedValue;
                    type = SequenceType.MakeSequenceType(SaxonType.GetItemType(constantValue, th),
                        SequenceTool.GetCardinality(constantValue));
                }
            }
            if (select is not null)
            {
                properties = select.SpecialProperties;
            }
            // a variable reference is non-creative even if its initializer is creative
            properties |= StaticProperty.NoNodesNewlyCreated;
            reference.SetStaticType(type, constantValue, properties);
        }
        if (IsRequiredParam)
        {
            (exec ?? throw new ArgumentNullException(nameof(exec))).RegisterGlobalParameter((GlobalParam)this);
        }
    }

    /// <summary>Type-checks the initializing expression against the declared type.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public void TypeCheck(ExpressionVisitor visitor)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var value = Body;
        if (value is null)
        {
            return;
        }
        if (value.IsUpdatingExpression)
        {
            throw new XPathException(
                "Initializing expression for global variable must not be an updating expression", "XUST0001");
        }
        var cit = Configuration.MakeContextItemStaticInfo(AnyItemType.Instance, Optionality.Optional);
        var value2 = TypeChecker.StrictTypeCheck(value.Simplify().TypeCheck(visitor, cit), RequiredType,
            () => new RoleDiagnostic(RoleDiagnostic.Variable, VariableQName.DisplayName, 0), visitor.StaticContext);
        if (visitor.ObtainOptimizer().OptimizerOptions.IsSet(OptimizerOptions.Miscellaneous))
        {
            value2 = value2.Optimize(visitor, cit);
        }
        Body = value2;
        // the initializing expression may declare local variables
        var map = new SlotManager();
        var slots = ExpressionTool.AllocateSlots(value2, 0, map);
        if (slots > 0)
        {
            SetContainsLocals(map);
        }
        if (ReferenceEquals(RequiredType, SequenceType.AnySequence) && this is not GlobalParam)
        {
            // no type was declared: deduce one from the value
            try
            {
                var itemType = value.ItemType;
                var cardinality = value.Cardinality;
                RequiredType = SequenceType.MakeSequenceType(itemType, cardinality);
                IGroundedValue? constantValue = value2 is Literal lit ? lit.GroundedValue : null;
                foreach (var reference in References)
                {
                    if (reference is VariableReference vr)
                    {
                        vr.RefineVariableType(itemType, cardinality, constantValue, value.SpecialProperties);
                    }
                }
            }
#pragma warning disable CA1031 // as in the Java: references to variables and functions may still be unbound
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }
    }

    /// <summary>
    /// Looks for a cycle of global variables and functions that use each other, which is a
    /// static error in XQuery (XPST0008 for a variable that uses itself, else XQDY0054).
    /// </summary>
    /// <param name="referees">The variables and functions being checked, outermost first.</param>
    /// <param name="globalFunctionLibrary">The query's functions.</param>
    /// <exception cref="XPathException">There's a cycle.</exception>
    public void LookForCycles(List<object> referees, XQueryFunctionLibrary globalFunctionLibrary)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, this);
        if (referees is null)
        {
            throw new ArgumentNullException(nameof(referees));
        }
        if (referees.Contains(this))
        {
            var s = referees.IndexOf(this);
            referees.Add(this);
            var messageBuilder = new StringBuilder("Circular definition of global variable: $" + VariableQName.DisplayName);
            for (var i = s; i < referees.Count - 1; i++)
            {
                if (i != s)
                {
                    messageBuilder.Append(", which");
                }
                if (referees[i + 1] is GlobalVariable next)
                {
                    messageBuilder.Append(" uses $").Append(next.VariableQName.DisplayName);
                }
                else if (referees[i + 1] is XQueryFunction nextFn)
                {
                    messageBuilder.Append(" calls ").Append(nextFn.FunctionName.DisplayName).Append('#')
                        .Append(nextFn.NumberOfParameters).Append("()");
                }
            }
            var message = messageBuilder.Append('.').ToString();
            string errorCode;
            if (PackageData!.IsXslt)
            {
                errorCode = "XTDE0640";
            }
            else if (s == 0 && referees.Count == 2)
            {
                // a simple self-reference, treated specially in XQuery
                errorCode = "XPST0008";
            }
            else
            {
                errorCode = "XQDY0054";
            }
            throw new XPathException(message, errorCode).AsStaticError().WithLocation(Location);
        }
        var select = Body;
        if (select is not null)
        {
            referees.Add(this);
            var list = new List<IBinding>(10);
            ExpressionTool.GatherReferencedVariables(select, list);
            foreach (var b in list)
            {
                (b as GlobalVariable)?.LookForCycles(referees, globalFunctionLibrary);
            }
            var flist = new List<SymbolicName.F>();
            ExpressionTool.GatherCalledFunctionNames(select, flist);
            foreach (var name in flist)
            {
                var f = globalFunctionLibrary.GetDeclarationByKey(name);
                if (!referees.Contains(f!))
                {
                    // recursive function calls are allowed
                    LookForFunctionCycles(f!, referees, globalFunctionLibrary);
                }
            }
            referees.RemoveAt(referees.Count - 1);
        }
    }

    private static void LookForFunctionCycles(XQueryFunction f, List<object> referees,
        XQueryFunctionLibrary globalFunctionLibrary)
    {
        var body = f.Body!;
        referees.Add(f);
        var list = new List<IBinding>(10);
        ExpressionTool.GatherReferencedVariables(body, list);
        foreach (var b in list)
        {
            (b as GlobalVariable)?.LookForCycles(referees, globalFunctionLibrary);
        }
        var flist = new List<SymbolicName.F>();
        ExpressionTool.GatherCalledFunctionNames(body, flist);
        foreach (var name in flist)
        {
            var qf = globalFunctionLibrary.GetDeclarationByKey(name);
            if (!referees.Contains(qf!))
            {
                // recursive function calls are allowed
                LookForFunctionCycles(qf!, referees, globalFunctionLibrary);
            }
        }
        referees.RemoveAt(referees.Count - 1);
    }

    /// <summary>
    /// Evaluates the initializing expression, with the global context item as its focus (if the
    /// component is in the top-level package).
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="target">The component being evaluated: the variable's own, or one in a package that uses it.</param>
    /// <exception cref="XPathException">A dynamic error, marked as an error in a global variable.</exception>
    public IGroundedValue GetSelectValue(IXPathContext context, Component? target)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var select = Body ?? throw new InvalidOperationException(
            "*** No select expression for global variable $" + VariableQName.DisplayName + "!!");
        if (select is Literal literal)
        {
            // the fast path for constant global variables
            return literal.GroundedValue;
        }
        try
        {
            var hasAccessToGlobalContext = true;
            if (context.Controller!.Executable is PreparedStylesheet exec)
            {
                hasAccessToGlobalContext = target is null || target.DeclaringPackage == exec.TopLevelPackage;
            }
            var c2 = context.NewCleanContext();
            c2.Origin = this;
            c2.CurrentIterator = hasAccessToGlobalContext ? new ManualIterator(context.Controller.GlobalContextItem) : null;
            if (StackFrameMap is not null)
            {
                c2.OpenStackFrame(StackFrameMap);
            }
            c2.SetCurrentComponent(target);
            var savedOutputState = c2.TemporaryOutputState;
            c2.TemporaryOutputState = StandardNames.XslVariable;
            c2.CurrentOutputUri = null;
            var result = select.MakeElaborator().Eagerly().Evaluate(c2).Materialize();
            c2.TemporaryOutputState = savedOutputState;
            return result;
        }
        catch (XPathException e) when (StackGuard.PassOn(MarkGlobalError(e)))
        {
            throw;
        }
    }

    // An error in evaluating a global variable isn't caught by a try expression around a
    // reference to the variable.
    private XPathException MarkGlobalError(XPathException e)
    {
        if (!VariableQName.HasUri(NamespaceUri.SaxonGeneratedVariable))
        {
            e.IsGlobalError = true;
        }
        return e;
    }

    /// <inheritdoc/>
    public virtual ISequence EvaluateVariable(IXPathContext context)
    {
        // Bug #6236: the target is the current component, if there is one
        var target = (context ?? throw new ArgumentNullException(nameof(context))).CurrentComponent ?? DeclaringComponent;
        return EvaluateVariable(context, target);
    }

    /// <summary>Evaluates the variable as a component: its own, or one in a package that uses it.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="target">The component.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public virtual ISequence EvaluateVariable(IXPathContext context, Component? target)
    {
        var b = (context ?? throw new ArgumentNullException(nameof(context))).Controller!.GetBindery(PackageData!);
        var failure = b.GetFailure(this);
        if (failure is not null)
        {
            throw failure;
        }
        return b.GetGlobalVariable(BinderySlotNumber) ?? ActuallyEvaluate(context, target);
    }

    /// <summary>
    /// Works out the variable's value, the first time it's needed, checking for a circular
    /// dependency on another global variable, and keeps it in the bindery.
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="target">The component being evaluated.</param>
    /// <exception cref="XPathException">A dynamic error, or a circularity (XQDY0054 or XTDE0640).</exception>
    protected IGroundedValue ActuallyEvaluate(IXPathContext context, Component? target)
    {
        StackGuard.Check("Too many nested global variable evaluations: the stack is nearly full", SaxonErrorCode.SXLM0001, this, context);
        var controller = (context ?? throw new ArgumentNullException(nameof(context))).Controller!;
        var b = controller.GetBindery(PackageData!);
        try
        {
            // the first reference: check for circular dependencies, then evaluate it
            CheckCircularity(this, context);
            var slot = BinderySlotNumber;
            var value = GetSelectValue(context, target);
            lock (b.SyncRoot)
            {
                // two threads may evaluate it at once; both end up with the same value
                var temp = b.GetGlobalVariable(slot);
                if (temp is null)
                {
                    b.SetGlobalVariableValue(slot, value);
                }
                else
                {
                    value = temp;
                }
            }
            return value;
        }
        catch (XPathException.Circularity err)
        {
            err.SetErrorCode(PackageData!.IsXslt ? "XTDE0640" : "XQDY0054");
            err.XPathContext = context;
            err.IsGlobalError = true;
            // detected sooner next time
            b.SetFailure(this, err);
            throw err.WithLocation(Location);
        }
    }

    /// <summary>Registers that the variable being evaluated (if any) depends on this one.</summary>
    /// <param name="var">The variable about to be evaluated.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException.Circularity">The dependency makes a cycle.</exception>
    protected static void CheckCircularity(GlobalVariable var, IXPathContext context)
    {
        var controller = (context ?? throw new ArgumentNullException(nameof(context))).Controller!;
        var major = context as XPathContextMajor ?? GetMajorCaller(context);
        while (major is not null)
        {
            if (major.Origin is GlobalVariable origin)
            {
                controller.RegisterGlobalVariableDependency(origin, var);
                return;
            }
            major = GetMajorCaller(major);
        }
    }

    private static XPathContextMajor? GetMajorCaller(IXPathContext context)
    {
        var caller = context.Caller;
        while (caller is not null and not XPathContextMajor)
        {
            caller = caller.Caller;
        }
        return (XPathContextMajor?)caller;
    }

    /// <summary>The local slot number: always 0, as a global variable has none.</summary>
    public static int LocalSlotNumber => 0;

    /// <inheritdoc/>
    public StructuredQName VariableQName { get; set; } = null!;

    /// <summary>A description, for messages.</summary>
    public string Description => VariableQName.HasUri(NamespaceUri.SaxonGeneratedVariable)
        ? "optimizer-generated global variable select=\"" + Body!.ToShortString() + '"'
        : "global variable " + VariableQName.DisplayName;

    /// <inheritdoc/>
    public void AddReference(VariableReference reference, bool isLoopingReference)
    {
        // no action
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        var asParam = this is GlobalParam && !IsStatic; // Saxon bug 4035: static parameters are exported as variables
        output.StartElement(asParam ? "globalParam" : "globalVariable");
        output.EmitAttribute("name", VariableQName);
        output.EmitAttribute("as", RequiredType.ToAlphaCode());
        output.EmitAttribute("line", LineNumber);
        output.EmitAttribute("module", SystemId);
        if (StackFrameMap is not null)
        {
            output.EmitAttribute("slots", StackFrameMap.NumberOfVariables);
        }
        if (DeclaringComponent is not null)
        {
            var vis = DeclaringComponent.Visibility;
            if (vis != Visibility.Undefined)
            {
                output.EmitAttribute("visibility", vis.ToString().ToUpperInvariant());
            }
        }
        var flags = "";
        if (IsAssignable)
        {
            flags += "a";
        }
        if (IsIndexedVariable)
        {
            flags += "x";
        }
        if (IsRequiredParam)
        {
            flags += "r";
        }
        if (IsStatic)
        {
            flags += "s";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        Body?.Export(output);
        output.EndElement();
    }
}
