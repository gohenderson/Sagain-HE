// Ported from net/sf/saxon/style/XSLFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:function</c> declaration.</summary>
/// <remarks>
/// <c>cache="yes"</c> and <c>new-each-time="no"</c> make a memo function. There is no streaming, no tail-call loops, no
/// <c>saxon:explain</c> and no <c>ixsl:updating</c> (which needs Saxon-EE). Streamability
/// values are checked but become unclassified, as in the Java without streaming.
/// </remarks>
internal sealed class XSLFunction : StyleElement, IStylesheetComponent
{
    private static readonly HashSet<string> StreamabilityValues = new(StringComparer.Ordinal)
    {
        "unclassified", "absorbing", "inspection", "filter", "shallow-descent", "deep-descent", "ascent",
    };

    private bool _doneAttributes;
    private string? _nameAtt;
    private string? _asAtt;
    private string? _extraAsAtt;
    private SequenceType? _resultType = SequenceType.AnySequence;
    private SlotManager? _stackFrameMap;
    private string? _overrideExtensionFunctionAtt;
    private bool _overrideExtensionFunction = true;
    private int _numberOfParameters = -1;
    private int _numberOfOptionalParameters = -1;
    private UserFunction? _compiledFunction;
    private Visibility _visibility = Visibility.Undefined;
    private string _streamability = "unclassified";
    private UserFunction.FunctionDeterminism _determinism = UserFunction.FunctionDeterminism.Proactive;
    private bool _memoFunction;
    private bool _explaining;

    /// <inheritdoc/>
    public Actor? Actor => _compiledFunction;

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        if (_doneAttributes)
        {
            return;
        }
        _doneAttributes = true;
        _overrideExtensionFunctionAtt = null;
        string? visibilityAtt = null;
        string? cacheAtt = null;
        string? newEachTimeAtt = null;
        string? streamabilityAtt = null;
        foreach (var att in Attributes())
        {
            var name = att.NodeName;
            var uri = name.NamespaceUri;
            var local = name.LocalPart;
            if (uri.IsEmpty)
            {
                switch (local)
                {
                    case "name":
                        _nameAtt = Whitespace.Trim(att.Value);
                        base.ObjectName = MakeQName(_nameAtt, null, "name");
                        break;
                    case "as":
                        _asAtt = att.Value;
                        break;
                    case "visibility":
                        visibilityAtt = Whitespace.Trim(att.Value);
                        break;
                    case "streamability":
                        streamabilityAtt = Whitespace.Trim(att.Value);
                        break;
                    case "override":
                        {
                            var overrideAtt = Whitespace.Trim(att.Value);
                            var isOverride = ProcessBooleanAttribute("override", overrideAtt);
                            if (_overrideExtensionFunctionAtt is not null)
                            {
                                if (isOverride != _overrideExtensionFunction)
                                {
                                    CompileError("Attributes override-extension-function and override are both used, but do not match", "XTSE0020");
                                }
                            }
                            else
                            {
                                _overrideExtensionFunctionAtt = overrideAtt;
                                _overrideExtensionFunction = isOverride;
                            }
                            IssueWarning("The xsl:function/@override attribute is deprecated; use override-extension-function", SaxonErrorCode.SXWN9014);
                            break;
                        }
                    case "override-extension-function":
                        {
                            var overrideExtAtt = Whitespace.Trim(att.Value);
                            var overrideExt = ProcessBooleanAttribute("override-extension-function", overrideExtAtt);
                            if (_overrideExtensionFunctionAtt is not null)
                            {
                                if (overrideExt != _overrideExtensionFunction)
                                {
                                    CompileError("Attributes override-extension-function and override are both used, but do not match", "XTSE0020");
                                }
                            }
                            else
                            {
                                _overrideExtensionFunctionAtt = overrideExtAtt;
                                _overrideExtensionFunction = overrideExt;
                            }
                            break;
                        }
                    case "cache":
                        cacheAtt = Whitespace.Trim(att.Value);
                        break;
                    case "new-each-time":
                        newEachTimeAtt = Whitespace.Trim(att.Value);
                        break;
                    default:
                        CheckUnknownAttribute(name);
                        break;
                }
            }
            else if (uri.Equals(NamespaceUri.Saxon))
            {
                if (IsExtensionAttributeAllowed(name.DisplayName))
                {
                    if (local == "memo-function")
                    {
                        // Memo functions need the Professional Edition, so the attribute is
                        // otherwise ignored, as in the Java's Saxon-HE.
                        IssueWarning("saxon:memo-function is deprecated: use cache='yes'", SaxonErrorCode.SXWN9014);
                    }
                    else if (local == "as")
                    {
                        IsExtensionAttributeAllowed(name.DisplayName);
                        _extraAsAtt = att.Value;
                    }
                    else if (local == "explain" && IsYes(Whitespace.Trim(att.Value)))
                    {
                        _explaining = true;
                    }
                }
            }
            else if (uri.Equals(NamespaceUri.Ixsl))
            {
                // ixsl:updating needs Saxon-EE; the attribute is otherwise ignored.
                IsExtensionAttributeAllowed(name.DisplayName);
            }
            else
            {
                CheckUnknownAttribute(name);
            }
        }
        if (_nameAtt is null)
        {
            ReportAbsence("name");
            _nameAtt = "xsl:unnamed-function-" + GenerateIdString();
        }
        if (_asAtt is not null)
        {
            try
            {
                _resultType = MakeSequenceType(_asAtt);
            }
            catch (XPathException e)
            {
                CompileErrorInAttribute(e, "as");
            }
        }
        if (_extraAsAtt is not null)
        {
            CompileWarning("saxon:as is deprecated", SaxonErrorCode.SXWN9053);
            SequenceType extraResultType;
            try
            {
                extraResultType = MakeExtendedSequenceType(_extraAsAtt);
            }
            catch (XPathException e)
            {
                CompileErrorInAttribute(e, "saxon:as");
                extraResultType = _resultType!;
            }
            if (_asAtt is not null)
            {
                var rel = Subsumption.SequenceTypeRelationship(extraResultType, _resultType!);
                if (rel is Affinity.SameType or Affinity.SubsumedBy)
                {
                    _resultType = extraResultType;
                }
                else
                {
                    CompileErrorInAttribute("When both are present, @saxon:as must be a subtype of @as", "SXER7TBA", "saxon:as");
                }
            }
            else
            {
                _resultType = extraResultType;
            }
        }
        _visibility = visibilityAtt is null ? Visibility.Private : InterpretVisibilityValue(visibilityAtt, "");
        if (streamabilityAtt is null)
        {
            _streamability = "unclassified";
        }
        else
        {
            _streamability = GetStreamabilityValue(streamabilityAtt);
            if (IsStreaming(_streamability))
            {
                var streamable = ProcessStreamableAtt("yes");
                if (!streamable)
                {
                    _streamability = "unclassified";
                }
            }
        }
        if (newEachTimeAtt is not null)
        {
            if (newEachTimeAtt == "maybe")
            {
                _determinism = UserFunction.FunctionDeterminism.Elidable;
            }
            else
            {
                var b = ProcessBooleanAttribute("new-each-time", newEachTimeAtt);
                _determinism = b ? UserFunction.FunctionDeterminism.Proactive : UserFunction.FunctionDeterminism.Deterministic;
            }
        }
        var cache = false;
        if (cacheAtt is not null)
        {
            cache = ProcessBooleanAttribute("cache", cacheAtt);
        }
        if (_determinism == UserFunction.FunctionDeterminism.Deterministic || cache)
        {
            _memoFunction = true;
        }
    }

    // FunctionStreamabilityHelper.isStreaming: anything but unclassified (or absent).
    private static bool IsStreaming(string streamability) => streamability != "unclassified";

    private string GetStreamabilityValue(string s)
    {
        if (s.IndexOf(':') >= 0)
        {
            MakeQName(s, null, "streamability");
            return "unclassified";
        }
        if (StreamabilityValues.Contains(s))
        {
            return s;
        }
        InvalidAttribute("streamability", "unclassified|absorbing|inspection|filter|shallow-descent|deep-descent|ascent");
        return "unclassified";
    }

    /// <summary>The function's name.</summary>
    public override StructuredQName? ObjectName
    {
        get
        {
            var qn = base.ObjectName;
            if (qn is null)
            {
                var att = GetAttributeValue(NamespaceUri.Null, "name");
                _nameAtt = att is null ? null : Whitespace.Trim(att);
                if (_nameAtt is null)
                {
                    return new StructuredQName("saxon", NamespaceUri.Saxon, "badly-named-function" + GenerateIdString());
                }
                qn = MakeQName(_nameAtt, null, "name");
                base.ObjectName = qn;
            }
            return qn;
        }
        set => base.ObjectName = value;
    }

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool MayContainParam() => true;

    /// <inheritdoc/>
    protected internal override bool IsPermittedChild(StyleElement child) => child is XSLLocalParam;

    /// <inheritdoc/>
    public override Visibility Visibility
    {
        get
        {
            if (_visibility == Visibility.Undefined)
            {
                var vAtt = GetAttributeValue(NamespaceUri.Null, "visibility");
                return vAtt is null ? Visibility.Private : InterpretVisibilityValue(Whitespace.Trim(vAtt), "");
            }
            return _visibility;
        }
    }

    /// <inheritdoc/>
    public SymbolicName? SymbolicName => new SymbolicName.F(ObjectName!, NumberOfParameters);

    /// <inheritdoc/>
    public void CheckCompatibility(Component component)
    {
        if (component is null)
        {
            throw new ArgumentNullException(nameof(component));
        }
        var compiled = CompiledFunction;
        var th = Configuration.TypeHierarchy;
        var other = (UserFunction)component.Actor;
        if (!compiled.SymbolicName.Equals(other.SymbolicName))
        {
            CompileError("The overriding xsl:function " + _nameAtt + " does not match the overridden function: " +
                         "the function name/arity does not match", "XTSE3070");
        }
        if (!compiled.DeclaredResultType.IsSameType(other.DeclaredResultType, th))
        {
            CompileError("The overriding xsl:function " + _nameAtt + " does not match the overridden function: " +
                         "the return type does not match", "XTSE3070");
        }
        if (compiled.Determinism != other.Determinism)
        {
            CompileError("The overriding xsl:function " + _nameAtt + " does not match the overridden function: " +
                         "the new-each-time attribute does not match", "XTSE3070");
        }
        for (var i = 0; i < NumberOfParameters; i++)
        {
            if (!compiled.GetArgumentType(i).IsSameType(other.GetArgumentType(i), th))
            {
                CompileError("The overriding xsl:function " + _nameAtt + " does not match the overridden function: " +
                             "the type of the " + RoleDiagnostic.Ordinal(i + 1) + " argument does not match", "XTSE3070");
            }
        }
    }

    /// <summary>Whether this function overrides an extension function of the same name.</summary>
    public bool IsOverrideExtensionFunction
    {
        get
        {
            if (_overrideExtensionFunctionAtt is null)
            {
                PrepareAttributes();
            }
            return _overrideExtensionFunction;
        }
    }

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        _ = CompiledFunction;
        top.IndexFunction(decl);
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _stackFrameMap = new SlotManager();
        CheckTopLevel("XTSE0010", true);
        var arity = NumberOfParameters;
        if (arity == 0 && _streamability != "unclassified")
        {
            CompileError("A function with no arguments must have streamability=unclassified", "XTSE3155");
        }
        var maxArity = NumberOfParameters;
        var minArity = maxArity - NumberOfOptionalParameters;
        if (minArity <= 1 && maxArity >= 1)
        {
            // Saxon-HE imports no schemas, so the only atomic types are the built-in ones.
            var name = ObjectName!;
            if (name.HasUri(NamespaceUri.Schema) && BuiltInType.GetSchemaTypeByLocalName(name.LocalPart) is IPlainType)
            {
                CompileError("Stylesheet function clashes with constructor function for an imported atomic type", "XTSE0770");
            }
        }
        var xsltVersion = Compilation.CompilerInfo.XsltVersion;
        if (ObjectName!.HasUri(NamespaceUri.Null) && (xsltVersion < 40 || Visibility != Visibility.Private))
        {
            var reason = xsltVersion < 40
                ? "(XSLT 4.0 extensions are not enabled)"
                : "(No-namespace functions must be private)";
            CompileError("Function name must be in a namespace. " + reason, "XTSE0740");
        }
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        var exp = CompileSequenceConstructor(compilation, decl, false);
        if (exp is null)
        {
            exp = Literal.MakeEmptySequence();
        }
        else if (!Literal.IsEmptySequence(exp))
        {
            if (_visibility == Visibility.Abstract)
            {
                CompileError("A function defined with visibility='abstract' must have no body");
            }
            exp = exp.Simplify();
        }
        var fn = CompiledFunction;
        fn.Body = exp;
        fn.StackFrameMap = _stackFrameMap;
        BindParameterDefinitions(fn);
        fn.RetainedStaticContext = MakeRetainedStaticContext();
        fn.IsOverrideExtensionFunction = _overrideExtensionFunction;
        Compilation.CompilerInfo.CodeInjector?.Process(fn);
        var overridden = GetOverriddenComponent();
        if (overridden is not null)
        {
            CheckCompatibility(overridden);
        }
    }

    /// <inheritdoc/>
    public void Optimize(ComponentDeclaration declaration)
    {
        var fn = CompiledFunction;
        var exp = fn.Body!;
        ExpressionTool.ResetPropertiesWithinSubtree(exp);
        var visitor = MakeExpressionVisitor();
        var exp2 = exp.TypeCheck(visitor, ContextItemStaticInfo.Absent);
        exp2 = ExpressionTool.OptimizeComponentBody(exp2, Compilation, visitor, ContextItemStaticInfo.Absent, true);
        SetInstructionLocation(this, exp2);
        fn.Body = exp2;
        AllocateLocalSlots(exp2);
        if (exp2 != exp)
        {
            fn.Body = exp2;
        }
        // Mark tail calls, and wrap a body that has any in a loop that makes them. (Streamable
        // functions aren't ported.)
        if (Compilation.CompilerInfo.OptimizerOptions.IsSet(OptimizerOptions.TailCalls))
        {
            var tailCalls = exp2.MarkTailFunctionCalls(ObjectName!, NumberOfParameters);
            if (tailCalls != UserFunctionCall.NotTailCall)
            {
                fn.SetTailRecursive(tailCalls > 0, tailCalls > 1);
                exp2 = fn.Body!;
                fn.Body = new TailCallLoop(fn, exp2);
            }
        }
        if (_explaining)
        {
            exp2.Explain(Configuration.Logger);
        }
    }

    /// <inheritdoc/>
    public SlotManager? SlotManager => _stackFrameMap;

    /// <summary>The declared result type: any sequence if none is declared.</summary>
    public SequenceType ResultType
    {
        get
        {
            if (_resultType is null)
            {
                var asAtt = GetAttributeValue(NamespaceUri.Null, "as");
                if (asAtt is not null)
                {
                    try
                    {
                        _resultType = MakeSequenceType(asAtt);
                    }
                    catch (XPathException)
                    {
                        // Reported elsewhere.
                    }
                }
            }
            return _resultType ?? SequenceType.AnySequence;
        }
    }

    /// <summary>The number of parameters (the leading <c>xsl:param</c> children).</summary>
    public int NumberOfParameters
    {
        get
        {
            if (_numberOfParameters == -1)
            {
                _numberOfParameters = 0;
                foreach (var child in Children())
                {
                    if (child is XSLLocalParam)
                    {
                        _numberOfParameters++;
                    }
                    else
                    {
                        return _numberOfParameters;
                    }
                }
            }
            return _numberOfParameters;
        }
    }

    /// <summary>The number of optional parameters (with <c>required="no"</c>).</summary>
    public int NumberOfOptionalParameters
    {
        get
        {
            if (_numberOfOptionalParameters == -1)
            {
                _numberOfOptionalParameters = 0;
                foreach (var child in Children())
                {
                    if (child is XSLLocalParam lp)
                    {
                        var requiredAtt = lp.GetAttributeValue("required");
                        if (requiredAtt is not null && IsNo(Whitespace.Trim(requiredAtt)))
                        {
                            _numberOfOptionalParameters++;
                        }
                    }
                    else
                    {
                        return _numberOfOptionalParameters;
                    }
                }
            }
            return _numberOfOptionalParameters;
        }
    }

    /// <summary>Creates the function's parameters from its <c>xsl:param</c> children.</summary>
    /// <param name="fn">The function.</param>
    public void SetParameterDefinitions(UserFunction fn)
    {
        if (fn is null)
        {
            throw new ArgumentNullException(nameof(fn));
        }
        var parameters = new UserFunctionParameter[NumberOfParameters];
        var count = 0;
        foreach (var node in Children())
        {
            if (node is XSLLocalParam lp)
            {
                var param = new UserFunctionParameter
                {
                    RequiredType = lp.RequiredType,
                    VariableQName = lp.VariableQName,
                    SlotNumber = lp.SlotNumber,
                };
                parameters[count] = param;
                if (IsNo(Whitespace.Trim(lp.GetAttributeValue("required") ?? "")))
                {
                    param.IsRequired = false;
                }
                count++;
            }
            else
            {
                break;
            }
        }
        fn.SetParameterDefinitions(parameters);
    }

    private void BindParameterDefinitions(UserFunction fn)
    {
        var parameters = fn.ParameterDefinitions;
        var count = 0;
        foreach (var node in Children())
        {
            if (node is XSLLocalParam lp)
            {
                var param = parameters[count++];
                param.RequiredType = lp.RequiredType;
                param.VariableQName = lp.VariableQName;
                param.SlotNumber = lp.SlotNumber;
                lp.SourceBinding.FixupBinding(param);
            }
        }
    }

    /// <summary>The declared types of the parameters.</summary>
    public SequenceType[] ArgumentTypes
    {
        get
        {
            var types = new List<SequenceType>();
            foreach (var node in Children())
            {
                if (node is XSLLocalParam param)
                {
                    types.Add(param.RequiredType);
                }
            }
            return types.ToArray();
        }
    }

    /// <summary>The compiled function, made (without its body) the first time it is asked for.</summary>
    public UserFunction CompiledFunction
    {
        get
        {
            if (_compiledFunction is null)
            {
                PrepareAttributes();
                var fn = Configuration.NewUserFunction(_memoFunction);
                fn.PackageData = Compilation.PackageData;
                fn.FunctionName = ObjectName!;
                SetParameterDefinitions(fn);
                fn.SetResultType(ResultType);
                fn.LineNumber = LineNumber;
                fn.ColumnNumber = ColumnNumber;
                fn.SystemId = SystemId;
                fn.ObtainDeclaringComponent(this);
                fn.DeclaredVisibility = DeclaredVisibility;
                fn.Determinism = _determinism;
                fn.IsOverrideExtensionFunction = _overrideExtensionFunction;
                _compiledFunction = fn;
            }
            return _compiledFunction;
        }
    }
}
