// Ported from net/sf/saxon/expr/instruct/UserFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// A user-defined function: an <c>xsl:function</c>, a function declared in a query's prolog,
/// or the function an inline function expression (<c>function($x) { $x + 1 }</c>) makes. It
/// is a function item.
/// </summary>
/// <remarks>
/// Not ported: annotations on the function item (<c>getAnnotations</c>, <c>setAnnotations</c>),
/// as Saxon-HE's only annotation handler accepts every assertion and <c>fn:function-annotations</c>
/// is XPath 4.0's; inlining (<c>isInlineable</c>, <c>setInlineable</c>, <c>markAsInlined</c>),
/// which the port's optimizer doesn't do; updating functions (<c>setUpdating</c>,
/// <c>isUpdating</c>, <c>setIxslUpdating</c>, <c>callUpdating</c>), which need XQuery Update or
/// Saxon-JS; streamability (<c>setDeclaredStreamability</c>, <c>getDeclaredStreamability</c>,
/// <c>prepareForStreaming</c>; an exported function's streamability flag is always "U",
/// unclassified), <c>deepEquals</c> (Saxon's own deep equality), and XPath 4.0's
/// optional parameters (<c>setArityRange</c>, <c>getDefaultValueExpression</c>,
/// <c>makeExpandedArgumentArray</c>) with the <c>FunctionDefinition</c> interface
/// (<c>getNumberOfParameters</c>, <c>getParameterName</c>). <c>acceptsNodesWithoutAtomization</c>
/// isn't ported, as nothing calls it. The Java's <c>Determinism</c> is
/// <see cref="FunctionDeterminism"/>.
/// </remarks>
internal class UserFunction : Actor, IFunctionItem, IContextOriginator, Trace.ITraceableComponent
{
    private static readonly string SaxonDotEqName = "Q{" + NamespaceUri.Saxon + "}dot";
    private readonly object _lock = new();
    private StructuredQName? _functionName;
    private UserFunctionParameter[] _parameterDefinitions = [];
    private SequenceType _resultType = SequenceType.AnySequence;
    private SequenceType _declaredResultType = SequenceType.AnySequence;
    private volatile ISequenceEvaluator? _bodyEvaluator;
    private PushEvaluator? _pushEvaluator;

    /// <summary>The function's name (for an inline function, a made-up name in the anonymous namespace).</summary>
    public StructuredQName FunctionName
    {
        get => _functionName ?? throw new InvalidOperationException("The function has no name");
        set => _functionName = value;
    }

    StructuredQName? IFunctionItem.FunctionName => _functionName;

    /// <inheritdoc/>
    public string Description
    {
        get
        {
            var name = FunctionName;
            if (!name.HasUri(NamespaceUri.Anonymous))
            {
                return name.DisplayName;
            }
            var first = true;
            var sb = new StringBuilder("function");
            if (_parameterDefinitions.Length != 1 || _parameterDefinitions[0].VariableQName.EQName != SaxonDotEqName)
            {
                sb.Append('(');
                foreach (var param in _parameterDefinitions)
                {
                    if (first)
                    {
                        first = false;
                    }
                    else
                    {
                        sb.Append(", ");
                    }
                    sb.Append('$').Append(param.VariableQName.DisplayName);
                }
                sb.Append(')');
            }
            sb.Append('{');
            var body = Body;
            if (body is null)
            {
                sb.Append("...");
            }
            else
            {
                sb.Append(body.ToShortString().Replace("$saxon:dot!", ""));
            }
            sb.Append('}');
            return sb.ToString();
        }
    }

    /// <inheritdoc/>
    public override SymbolicName SymbolicName => new SymbolicName.F(FunctionName, Arity);

    /// <summary>"xsl:function", for traces.</summary>
    public override string TracingTag => "xsl:function";

    /// <summary>Gives a trace listener the function's name and arity.</summary>
    /// <param name="consumer">Takes each property.</param>
    public void GatherProperties(Action<string, object?> consumer)
    {
        (consumer ?? throw new ArgumentNullException(nameof(consumer)))("name", FunctionName);
        consumer("arity", Arity);
    }

    /// <summary>The function's name, or null if it's anonymous.</summary>
    public StructuredQName? ObjectName => FunctionName;

    /// <inheritdoc/>
    public IFunctionItemType FunctionItemType => GetFunctionItemType(_parameterDefinitions.Length);

    /// <summary>The function's type, for a call with the first <paramref name="arity"/> arguments.</summary>
    /// <param name="arity">The arity.</param>
    public IFunctionItemType GetFunctionItemType(int arity)
    {
        var argTypes = new SequenceType[arity];
        for (var i = 0; i < arity; i++)
        {
            argTypes[i] = _parameterDefinitions[i].RequiredType;
        }
        return new SpecificFunctionType(argTypes, ResultType);
    }

    /// <inheritdoc/>
    public OperandRole[] GetOperandRoles()
    {
        // The Java's first role depends on an XSLT function's declared streamability; for
        // XPath's functions it is unclassified, which gives the same as the others.
        var roles = new OperandRole[Arity];
        for (var i = 0; i < roles.Length; i++)
        {
            var required = GetArgumentType(i);
            roles[i] = new OperandRole(0, OperandRole.GetTypeDeterminedUsage(required.PrimaryType), required);
        }
        return roles;
    }

    /// <summary>The parameters.</summary>
    public UserFunctionParameter[] ParameterDefinitions => _parameterDefinitions;

    /// <summary>Sets the parameters.</summary>
    /// <param name="parameters">The parameters.</param>
    public virtual void SetParameterDefinitions(UserFunctionParameter[] parameters)
    {
        _parameterDefinitions = parameters ?? throw new ArgumentNullException(nameof(parameters));
        MinimumArity = 0;
        foreach (var param in parameters)
        {
            if (param.IsRequired)
            {
                MinimumArity++;
            }
        }
    }

    /// <summary>How far calls of an XSLT function may be merged (its <c>new-each-time</c> attribute) (Java <c>Determinism</c>, the name of the property here).</summary>
    public enum FunctionDeterminism
    {
        /// <summary>Every call gives the same result for the same arguments (<c>new-each-time="no"</c>).</summary>
        Deterministic,

        /// <summary>Every call creates new nodes (<c>new-each-time="yes"</c>, the default).</summary>
        Proactive,

        /// <summary>Calls may or may not be merged (<c>new-each-time="maybe"</c>).</summary>
        Elidable,
    }

    /// <summary>The function's determinism: proactive unless an XSLT function says otherwise.</summary>
    public FunctionDeterminism Determinism { get; set; } = FunctionDeterminism.Proactive;

    /// <summary>The number of arguments that must be supplied.</summary>
    public int MinimumArity { get; private set; }

    /// <summary>The parameters' names.</summary>
    public StructuredQName[] ParameterNames
    {
        get
        {
            var names = new StructuredQName[_parameterDefinitions.Length];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = _parameterDefinitions[i].VariableQName;
            }
            return names;
        }
    }

    /// <summary>Sets the declared result type.</summary>
    /// <param name="resultType">The type.</param>
    public void SetResultType(SequenceType resultType)
    {
        _declaredResultType = resultType ?? throw new ArgumentNullException(nameof(resultType));
        _resultType = resultType;
    }

    /// <summary>
    /// The result type: the declared one or, when that is <c>item()*</c>, the body's static type,
    /// taken only when the body calls no user functions (to keep recursion from going round).
    /// </summary>
    public SequenceType ResultType
    {
        get
        {
            if (ReferenceEquals(_resultType, SequenceType.AnySequence) && Body is not null && !ContainsUserFunctionCalls(Body))
            {
                _resultType = SequenceType.MakeSequenceType(Body.ItemType, Body.Cardinality);
            }
            return _resultType;
        }
    }

    private static bool ContainsUserFunctionCalls(Expression exp)
    {
        if (exp is UserFunctionCall)
        {
            return true;
        }
        foreach (var o in exp.Operands())
        {
            if (ContainsUserFunctionCalls(o.ChildExpression))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The declared result type.</summary>
    public SequenceType DeclaredResultType => _declaredResultType;

    /// <summary>The declared type of an argument.</summary>
    /// <param name="n">The argument's position, from 0.</param>
    public SequenceType GetArgumentType(int n) => _parameterDefinitions[n].RequiredType;

    /// <summary>
    /// Records whether the body contains tail calls.
    /// </summary>
    /// <param name="tailCalls">Whether it contains a tail call on any function.</param>
    /// <param name="recursiveTailCalls">Whether it contains a tail call on this function.</param>
    public void SetTailRecursive(bool tailCalls, bool recursiveTailCalls)
    {
        ContainsTailCalls = tailCalls;
        IsTailRecursive = recursiveTailCalls;
    }

    /// <summary>Whether the body contains a tail call on any function.</summary>
    public bool ContainsTailCalls { get; private set; }

    /// <summary>Whether the body contains a tail call on this function.</summary>
    public bool IsTailRecursive { get; private set; }

    /// <summary>How the body is evaluated: eagerly if it's tail-recursive, otherwise lazily.</summary>
    public ISequenceEvaluator BodyEvaluator
    {
        get
        {
            if (_bodyEvaluator is null)
            {
                ComputeEvaluationMode();
            }
            return _bodyEvaluator!;
        }
        set => _bodyEvaluator = value;
    }

    /// <summary>Decides how the body is evaluated.</summary>
    /// <remarks>
    /// A function with tail calls on itself is evaluated eagerly, because the caller needs to know
    /// whether a tail call was asked for: a lazy result would let the request escape and reappear
    /// anywhere. Streamability isn't ported.
    /// </remarks>
    public virtual void ComputeEvaluationMode()
    {
        var elaborator = (Body ?? throw new InvalidOperationException("No body")).MakeElaborator();
        _bodyEvaluator = IsTailRecursive ? elaborator.Eagerly() : elaborator.Lazily(true, false);
    }

    /// <inheritdoc/>
    public int Arity => _parameterDefinitions.Length;

    /// <inheritdoc/>
    public bool IsSequenceVariadic => false;

    /// <summary>The number of references to the function.</summary>
    public int ReferenceCount { get; private set; }

    /// <summary>Counts a reference to the function.</summary>
    public void IncrementReferenceCount() => ReferenceCount++;

    /// <summary>Whether the function is kept when its package is exported: it is used, it isn't
    /// private, or the package keeps unused functions. (Only Saxon-EE's package export asks; as in
    /// the Java, the package must be a stylesheet package.)</summary>
    public override bool IsExportable =>
        ReferenceCount > 0 ||
        (DeclaredVisibility != Visibility.Undefined && DeclaredVisibility != Visibility.Private) ||
        ((Style.StylesheetPackage)PackageData!).IsRetainUnusedFunctions;

    /// <summary>
    /// Whether the function overrides an extension function of the same name (XSLT
    /// <c>override-extension-function</c>, or <c>override</c> in XSLT 2.0); true by default.
    /// </summary>
    public bool IsOverrideExtensionFunction { get; set; } = true;

    /// <summary>Type-checks the body, and checks it against the declared result type.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <exception cref="XPathException">A static error in the body.</exception>
    public void TypeCheck(ExpressionVisitor visitor)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var exp = Body ?? throw new InvalidOperationException("No body");
        if (exp is ValueOf valueOf
            && valueOf.Select.ItemType.IsAtomicType
            && _declaredResultType.PrimaryType.IsAtomicType
            && !ReferenceEquals(_declaredResultType.PrimaryType, BuiltInAtomicType.String))
        {
            visitor.StaticContext.IssueWarning(
                "A function that computes atomic values should use xsl:sequence rather than xsl:value-of",
                SaxonErrorCode.SXWN9032, Location);
        }
        ExpressionTool.ResetPropertiesWithinSubtree(exp);
        Expression exp2;
        try
        {
            var info = ContextItemStaticInfo.Absent;
            exp2 = exp.TypeCheck(visitor, info);
            if (!_declaredResultType.Equals(SequenceType.AnySequence))
            {
                var errorCode = PackageData is { IsXslt: true } && _functionName is not null ? "XTTE0780" : "XPTY0004";
                RoleDiagnostic Role() => new(RoleDiagnostic.FunctionResult,
                    _functionName is null ? "" : _functionName.DisplayName + "#" + Arity, 0, errorCode);
                exp2 = visitor.Configuration.GetTypeChecker(false).StaticTypeCheck(exp2, _declaredResultType, Role, visitor);
            }
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(Location)))
        {
            throw;
        }
        if (exp2 != exp)
        {
            Body = exp2;
        }
    }

    /// <inheritdoc/>
    public IXPathContext MakeNewContext(IXPathContext callingContext, IContextOriginator? originator)
    {
        if (callingContext is null)
        {
            throw new ArgumentNullException(nameof(callingContext));
        }
        var c2 = callingContext.NewCleanContext();
        c2.TemporaryOutputState = StandardNames.XslFunction;
        c2.CurrentOutputUri = null;
        c2.SetCurrentComponent(DeclaringComponent); // the caller overrides it if necessary
        c2.Origin = originator;
        return c2;
    }

    /// <summary>Whether the function is a memo function, which remembers the results of earlier calls.</summary>
    public virtual bool IsMemoFunction => false;

    /// <inheritdoc/>
    public virtual ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (_bodyEvaluator is null)
        {
            lock (_lock)
            {
                if (_bodyEvaluator is null)
                {
                    ComputeEvaluationMode();
                }
            }
        }
        // UserFunctionCall checks the stack too, but a function called dynamically (an inline
        // function calling itself through a variable, or one called by a higher-order
        // function) doesn't come through there. In the Java such a recursion ends in a
        // StackOverflowError, which a caller can catch; in .NET it would end the process.
        StackGuard.Check("Too many nested function calls. May be due to infinite recursion",
            SaxonErrorCode.SXLM0001, Location, context);
        var c2 = (XPathContextMajor)context;
        c2.SetStackFrame(StackFrameMap, arguments);
        try
        {
            return _bodyEvaluator!.Evaluate(c2);
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(Location).MaybeWithContext(c2)))
        {
            throw;
        }
    }

    /// <summary>
    /// Calls the function in push mode, writing its result to <paramref name="output"/>: the
    /// body is evaluated in push mode too, so the nodes it constructs go straight to the output.
    /// </summary>
    /// <remarks>
    /// As in the Java, this doesn't go through <see cref="Call"/>: a memo function's cache
    /// isn't used (<see cref="MemoFunction"/> overrides only <c>call</c>), and an error isn't
    /// given the function's location.
    /// </remarks>
    /// <param name="context">The new context for the call, from <see cref="MakeNewContext"/>.</param>
    /// <param name="actualArgs">The arguments.</param>
    /// <param name="output">The destination.</param>
    public void Process(XPathContextMajor context, ISequence[] actualArgs, Event.IOutputter output)
    {
        (context ?? throw new ArgumentNullException(nameof(context))).SetStackFrame(StackFrameMap, actualArgs);
        PushEvaluator pushEvaluator;
        lock (_lock)
        {
            pushEvaluator = _pushEvaluator ??= (Body ?? throw new InvalidOperationException("No body")).MakeElaborator().ElaborateForPush();
        }
        Expression.DispatchTailCall(pushEvaluator(output, context));
    }

    /// <inheritdoc/>
    public bool IsTrustedResultType => false;

    /// <summary>
    /// Whether the other item is this same function. (Unlike other function items, the Java
    /// doesn't raise FOTY0015 here before XPath 4.0; <c>deepEquals</c> does.)
    /// </summary>
    /// <param name="other">The other function item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="options">The settings of the comparison.</param>
    public bool DeepEqual40(IFunctionItem other, IXPathContext context, DeepEqual.DeepEqualOptions options) =>
        ReferenceEquals(this, other);

    /// <inheritdoc/>
    public bool IsMap => false;

    /// <inheritdoc/>
    public bool IsArray => false;

    /// <inheritdoc/>
    public Genre Genre => Genre.Function;

    /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <inheritdoc/>
    public IItem? ItemAt(int n) => n == 0 ? this : null;

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length) => ItemDefaults.Subsequence(this, start, length);

    /// <inheritdoc/>
    public int Length => 1;

    /// <inheritdoc/>
    public bool EffectiveBooleanValue() => ExpressionTool.EffectiveBooleanValue(this);

    /// <inheritdoc/>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public IItem Head() => this;

    /// <inheritdoc/>
    public ISequenceIterator Iterate() => Tree.Iter.SingletonIterator.MakeIterator(this);

    /// <inheritdoc/>
    public IGroundedValue Materialize() => this;

    /// <inheritdoc/>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);

    /// <inheritdoc/>
    public UnicodeString UnicodeStringValue =>
        throw new XPathException("The string value of a function is not defined", "FOTY0014");

    /// <inheritdoc/>
    public string StringValue => UnicodeStringValue.ToString();

    /// <inheritdoc/>
    public string ToShortString() => Description;

    /// <inheritdoc/>
    public IAtomicSequence Atomize() => throw new XPathException("Functions cannot be atomized", "FOTY0013");

    /// <summary>The position of a parameter, or -1.</summary>
    /// <param name="name">The parameter's name.</param>
    public int GetPositionOfParameter(StructuredQName name)
    {
        for (var i = 0; i < _parameterDefinitions.Length; i++)
        {
            if (_parameterDefinitions[i].VariableQName.Equals(name))
            {
                return i;
            }
        }
        return -1;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("function");
        if (FunctionName is not null)
        {
            output.EmitAttribute("name", FunctionName);
            output.EmitAttribute("line", LineNumber);
            output.EmitAttribute("module", SystemId);
        }
        var flags = Determinism switch
        {
            FunctionDeterminism.Proactive => "p",
            FunctionDeterminism.Elidable => "e",
            _ => "d",
        };
        if (IsMemoFunction)
        {
            flags += "m";
        }
        // Streamability isn't ported (Saxon-EE): every function is unclassified.
        flags += "U";
        output.EmitAttribute("flags", flags);
        output.EmitAttribute("as", DeclaredResultType.ToAlphaCode());
        output.EmitAttribute("slots", StackFrameMap!.NumberOfVariables);
        foreach (var p in _parameterDefinitions)
        {
            output.StartElement("arg");
            output.EmitAttribute("name", p.VariableQName);
            output.EmitAttribute("as", p.RequiredType.ToAlphaCode());
            output.EndElement();
        }
        output.SetChildRole("body");
        Body!.Export(output);
        output.EndElement();
    }
}
