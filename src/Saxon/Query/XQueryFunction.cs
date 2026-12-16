// Ported from net/sf/saxon/query/XQueryFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Query;

/// <summary>
/// A function declared in the prolog of a query, as parsed: compiling it makes the
/// <see cref="UserFunction"/> that's called, and binds the calls made before then.
/// </summary>
/// <remarks>
/// Not ported: memo functions (<c>setMemoFunction</c>, <c>isMemoFunction</c>), as the parser
/// ignores <c>saxon:memo-function</c> with Saxon-HE's warning; parameters' default values
/// (<c>getDefaultValueExpression</c>, <c>setDefaultValueExpression</c>) and the
/// <c>FunctionDefinition</c> interface, which are XQuery 4.0's; updating functions
/// (<c>setUpdating</c>, <c>isUpdating</c>), which need XQuery Update and Saxon-EE; the
/// properties for diagnostics (<c>getProperty</c>, <c>getProperties</c>,
/// <c>getHostLanguage</c>, <c>getNamespaceResolver</c>), which nothing in Saxon-HE reads.
/// </remarks>
internal class XQueryFunction : IDeclaration
{
    private readonly List<UserFunctionParameter> _parameters = new(8);
    private List<IUserFunctionResolvable> _references = new(10);
    private ILocation _location = Loc.None;
    private UserFunction? _compiledFunction;
    private QueryModule? _staticContext;
    private Expression? _body;

    /// <summary>The function's name.</summary>
    public StructuredQName FunctionName { get; set; } = null!;

    /// <summary>The function's name, for messages.</summary>
    public string DisplayName => FunctionName.DisplayName;

    /// <summary>The declared result type (<c>item()*</c> if none was declared).</summary>
    public SequenceType ResultType { get; set; } = SequenceType.AnySequence;

    /// <summary>The body, as parsed and then compiled.</summary>
    public Expression? Body
    {
        get => _body;
        set => _body = value;
    }

    /// <summary>The module the function is declared in.</summary>
    public QueryModule StaticContext
    {
        get => _staticContext ?? throw new InvalidOperationException("No static context");
        set => _staticContext = value;
    }

    /// <summary>The package data of the module.</summary>
    public PackageData PackageData => StaticContext.PackageData;

    /// <summary>The annotations on the declaration.</summary>
    public AnnotationList Annotations { get; private set; } = AnnotationList.Empty;

    /// <summary>The compiled function, once it's compiled.</summary>
    public UserFunction? UserFunction => _compiledFunction;

    /// <summary>Adds a parameter.</summary>
    /// <param name="param">The parameter.</param>
    public void AddParameter(UserFunctionParameter param) =>
        _parameters.Add(param ?? throw new ArgumentNullException(nameof(param)));

    /// <summary>Sets where the function is declared.</summary>
    /// <param name="location">The location.</param>
    public void SetLocation(ILocation location) => _location = location ?? Loc.None;

    /// <summary>The name and arity, which identify the function.</summary>
    public SymbolicName.F IdentificationKey => new(FunctionName, _parameters.Count);

    /// <summary>The name and arity, which identify a function.</summary>
    /// <param name="qName">The name.</param>
    /// <param name="arity">The arity.</param>
    public static SymbolicName.F GetIdentificationKey(StructuredQName qName, int arity) => new(qName, arity);

    /// <summary>The declared types of the parameters.</summary>
    public SequenceType[] ArgumentTypes
    {
        get
        {
            var types = new SequenceType[_parameters.Count];
            for (var i = 0; i < _parameters.Count; i++)
            {
                types[i] = _parameters[i].RequiredType;
            }
            return types;
        }
    }

    /// <summary>The parameters.</summary>
    public UserFunctionParameter[] ParameterDefinitions => _parameters.ToArray();

    /// <summary>The position of the parameter with a given name, or -1.</summary>
    /// <param name="name">The name.</param>
    public int GetPositionOfParameter(StructuredQName name) =>
        _parameters.FindIndex(p => p.VariableQName.Equals(name));

    /// <summary>The name of a parameter.</summary>
    /// <param name="i">The parameter's position.</param>
    public StructuredQName GetParameterName(int i) => _parameters[i].VariableQName;

    /// <summary>The number of parameters.</summary>
    public int NumberOfParameters => _parameters.Count;

    /// <summary>
    /// The number of parameters that must be supplied: all of them, as parameters with default
    /// values (XQuery 4.0) aren't ported.
    /// </summary>
    public int MinimumArity => _parameters.Count;

    /// <summary>Registers a call or reference to bind to the function once it's compiled.</summary>
    /// <param name="ufc">The call or reference.</param>
    public void RegisterReference(IUserFunctionResolvable ufc) => _references.Add(ufc);

    /// <summary>Sets the annotations.</summary>
    /// <param name="annotations">The annotations.</param>
    public void SetAnnotations(AnnotationList annotations) => Annotations = annotations ?? AnnotationList.Empty;

    /// <summary>Whether the declaration has an annotation.</summary>
    /// <param name="name">The annotation's name.</param>
    public bool HasAnnotation(StructuredQName name) => Annotations.Includes(name);

    /// <summary>Whether the function is <c>%private</c>.</summary>
    public bool IsPrivate => HasAnnotation(Annotation.Private);

    /// <summary>
    /// Compiles the function: type-checks the body and makes the <see cref="UserFunction"/>,
    /// then binds the calls and references made so far.
    /// </summary>
    /// <exception cref="XPathException">A static error in the body.</exception>
    public void Compile()
    {
        var staticContext = StaticContext;
        var config = staticContext.Configuration;
        try
        {
            if (_compiledFunction is null)
            {
                var visitor = ExpressionVisitor.Make(staticContext);
                var map = new SlotManager();
                var parameters = ParameterDefinitions;
                for (var i = 0; i < parameters.Length; i++)
                {
                    parameters[i].SlotNumber = i;
                    map.AllocateSlotNumber(parameters[i].VariableQName, parameters[i]);
                }
                RetainedStaticContext? rsc = null;
                var body = _body ?? throw new InvalidOperationException("The function has no body");
                try
                {
                    rsc = staticContext.MakeRetainedStaticContext();
                    body.SetRetainedStaticContext(rsc);
                    body = body.Simplify().TypeCheck(visitor, ContextItemStaticInfo.Absent);
                    var name = FunctionName.DisplayName;
                    body = config.GetTypeChecker(false).StaticTypeCheck(
                        body, ResultType, () => new RoleDiagnostic(RoleDiagnostic.FunctionResult, name, 0), visitor);
                }
                catch (XPathException e)
                {
                    e.MaybeSetLocation(this);
                    if (e.IsReportableStatically)
                    {
                        throw;
                    }
                    Expression newBody = new ErrorExpression(e);
                    ExpressionTool.CopyLocationInfo(body, newBody);
                    body = newBody;
                }
                _body = body;
                _compiledFunction = new UserFunction
                {
                    RetainedStaticContext = rsc,
                    PackageData = staticContext.PackageData,
                    Body = body,
                    FunctionName = FunctionName,
                    LineNumber = _location.LineNumber,
                    ColumnNumber = _location.ColumnNumber,
                    SystemId = _location.SystemId,
                    StackFrameMap = map,
                };
                _compiledFunction.SetParameterDefinitions(parameters);
                _compiledFunction.SetResultType(ResultType);
                if (staticContext.UserQueryContext!.IsCompileWithTracing)
                {
                    staticContext.CodeInjector!.Process(_compiledFunction);
                    _body = _compiledFunction.Body;
                }
            }
            FixupReferences();
        }
        catch (XPathException e)
        {
            e.MaybeSetLocation(this);
            throw;
        }
    }

    /// <summary>Optimizes the compiled function's body, and allocates its local variables' slots.</summary>
    /// <exception cref="XPathException">A static error found while optimizing.</exception>
    public void Optimize()
    {
        // The Java checks first that an updating function's body is updating and other
        // functions' bodies aren't (XQuery Update, which needs Saxon-EE).
        var compiled = _compiledFunction ?? throw new InvalidOperationException("Not compiled");
        var body = _body!;
        var visitor = ExpressionVisitor.Make(StaticContext);
        var opt = visitor.ObtainOptimizer();
        var arity = _parameters.Count;
        if (opt.IsOptionSet(OptimizerOptions.Miscellaneous))
        {
            body = body.Optimize(visitor, ContextItemStaticInfo.Absent);
        }
        body.ParentExpression = null;
        if (opt.IsOptionSet(OptimizerOptions.LoopLifting))
        {
            body = LoopLifter.Process(body, visitor, ContextItemStaticInfo.Absent);
        }
        // The Java then extracts global variables (Saxon-EE).
        // Mark tail calls within the function body. (Updating functions aren't ported.)
        if (opt.IsOptionSet(OptimizerOptions.TailCalls))
        {
            var tailCalls = body.MarkTailFunctionCalls(FunctionName, arity);
            if (tailCalls != UserFunctionCall.NotTailCall)
            {
                compiled.Body = body;
                compiled.SetTailRecursive(tailCalls > 0, tailCalls > 1);
                body = new TailCallLoop(compiled, body);
            }
        }
        _body = body;
        compiled.Body = body;
        ExpressionTool.AllocateSlots(body, arity, compiled.StackFrameMap);
    }

    /// <summary>Binds the calls and references registered so far to the compiled function.</summary>
    public void FixupReferences()
    {
        foreach (var ufc in _references)
        {
            ufc.SetFunction(_compiledFunction!);
        }
    }

    /// <summary>Type-checks the calls on the function against its signature.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <exception cref="XPathException">A static type error in a call.</exception>
    public void CheckReferences(ExpressionVisitor visitor)
    {
        foreach (var ufr in _references)
        {
            if (ufr is UserFunctionCall ufc)
            {
                ufc.CheckFunctionCall(_compiledFunction!, visitor);
            }
        }
        // clear the list of references, so that more can be added in another module
        _references = new List<IUserFunctionResolvable>(0);
    }

    /// <summary>The function's name, as the name of the object declared.</summary>
    public StructuredQName ObjectName => FunctionName;

    /// <inheritdoc/>
    public string? SystemId => _location.SystemId;

    /// <inheritdoc/>
    public int LineNumber => _location.LineNumber;

    /// <inheritdoc/>
    public string? PublicId => null;

    /// <inheritdoc/>
    public int ColumnNumber => -1;

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;

    /// <summary>Writes the function to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void Explain(ExpressionPresenter output)
    {
        output.StartElement("declareFunction");
        output.EmitAttribute("name", FunctionName.DisplayName);
        output.EmitAttribute("arity", NumberOfParameters);
        if (_compiledFunction is null)
        {
            output.EmitAttribute("unreferenced", "true");
        }
        else
        {
            if (_compiledFunction.IsMemoFunction)
            {
                output.EmitAttribute("memo", "true");
            }
            output.EmitAttribute("tailRecursive", _compiledFunction.IsTailRecursive ? "true" : "false");
            Body!.Export(output);
        }
        output.EndElement();
    }
}
