// Ported from net/sf/saxon/expr/instruct/EvaluateInstr.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Style;
using Sagain.Sxpath;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:evaluate</c>: it compiles an XPath expression given as a string, at
/// run time, and evaluates it.
/// </summary>
/// <remarks>
/// Compiled expressions are kept in a cache for each instruction, held by the controller and
/// keyed by the expression's text, base URI, schema awareness and namespace context (Java
/// override not needed: <c>CacheKey</c>, a value tuple is the key). Not ported:
/// <c>setActualParameters</c>, the Java's other name for <c>setActualParams</c>.
/// </remarks>
internal sealed class EvaluateInstr : Expression
{
    private static readonly StringValue SvDefaultCollation = new("default-collation");

    private Operand? _xpathOp;
    private readonly SequenceType _requiredType;
    private readonly Operand? _contextItemOp;
    private readonly Operand? _baseUriOp;
    private readonly Operand? _namespaceContextOp;
    private readonly Operand? _schemaAwareOp;
    private Operand? _optionsOp;
    private Operand? _dynamicParamsOp;

    /// <summary>Makes the instruction.</summary>
    /// <param name="xpath">The expression's text.</param>
    /// <param name="requiredType">The required type of the result (<c>as</c>).</param>
    /// <param name="contextItemExpr">The context item (<c>context-item</c>), or null.</param>
    /// <param name="baseUriExpr">The static base URI (<c>base-uri</c>), or null.</param>
    /// <param name="namespaceContextExpr">The node whose in-scope namespaces are used
    /// (<c>namespace-context</c>), or null.</param>
    /// <param name="schemaAwareExpr">Whether the expression is schema-aware (<c>schema-aware</c>), or null.</param>
    public EvaluateInstr(Expression? xpath, SequenceType requiredType, Expression? contextItemExpr, Expression? baseUriExpr,
                         Expression? namespaceContextExpr, Expression? schemaAwareExpr)
    {
        if (xpath is not null)
        {
            _xpathOp = new Operand(this, xpath, OperandRole.SingleAtomic);
        }
        if (contextItemExpr is not null)
        {
            _contextItemOp = new Operand(this, contextItemExpr, OperandRole.Navigate);
        }
        if (baseUriExpr is not null)
        {
            _baseUriOp = new Operand(this, baseUriExpr, OperandRole.SingleAtomic);
        }
        if (namespaceContextExpr is not null)
        {
            _namespaceContextOp = new Operand(this, namespaceContextExpr, OperandRole.Inspect);
        }
        if (schemaAwareExpr is not null)
        {
            _schemaAwareOp = new Operand(this, schemaAwareExpr, OperandRole.SingleAtomic);
        }
        _requiredType = requiredType;
    }

    /// <summary>Sets the <c>saxon:options</c> expression (a map).</summary>
    /// <param name="options">The expression.</param>
    public void SetOptionsExpression(Expression options) => _optionsOp = new Operand(this, options, OperandRole.Absorb);

    /// <summary>The default namespace for elements and types in the expression, from the stylesheet.</summary>
    /// <remarks>As in the Java, it is kept (for export) but not used: the namespace context gives it.</remarks>
    public NamespaceUri? DefaultXPathNamespace { get; set; }

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        TypeCheckChildren(visitor, contextInfo);
        WithParam.TypeCheck(ActualParams, visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        OptimizeChildren(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => _requiredType.PrimaryType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => _requiredType.Cardinality;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnFocus | StaticProperty.DependsOnXsltContext;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var sub = new List<Operand>(8);
        if (_xpathOp is not null)
        {
            sub.Add(_xpathOp);
        }
        if (_contextItemOp is not null)
        {
            sub.Add(_contextItemOp);
        }
        if (_baseUriOp is not null)
        {
            sub.Add(_baseUriOp);
        }
        if (_namespaceContextOp is not null)
        {
            sub.Add(_namespaceContextOp);
        }
        if (_schemaAwareOp is not null)
        {
            sub.Add(_schemaAwareOp);
        }
        if (_dynamicParamsOp is not null)
        {
            sub.Add(_dynamicParamsOp);
        }
        if (_optionsOp is not null)
        {
            sub.Add(_optionsOp);
        }
        WithParam.GatherOperands(ActualParams, sub);
        return sub;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var e2 = new EvaluateInstr(Xpath.Copy(rebindings), _requiredType,
                                   ContextItemExpr?.Copy(rebindings),
                                   BaseUriExpr?.Copy(rebindings),
                                   NamespaceContextExpr?.Copy(rebindings),
                                   SchemaAwareExpr?.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, e2);
        e2.SetRetainedStaticContext(RetainedStaticContext);
        e2.ActualParams = WithParam.Copy(e2, ActualParams, rebindings);
        if (_optionsOp is not null)
        {
            e2.SetOptionsExpression(_optionsOp.ChildExpression.Copy(rebindings));
        }
        if (_dynamicParamsOp is not null)
        {
            e2.DynamicParams = _dynamicParamsOp.ChildExpression.Copy(rebindings);
        }
        e2.DefaultXPathNamespace = DefaultXPathNamespace;
        return e2;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <summary>The expression's text.</summary>
    public Expression Xpath
    {
        get => _xpathOp!.ChildExpression;
        set
        {
            if (_xpathOp is null)
            {
                _xpathOp = new Operand(this, value, OperandRole.SingleAtomic);
            }
            else
            {
                _xpathOp.ChildExpression = value;
            }
        }
    }

    /// <summary>The context item, or null.</summary>
    public Expression? ContextItemExpr => _contextItemOp?.ChildExpression;

    /// <summary>The static base URI, or null.</summary>
    public Expression? BaseUriExpr => _baseUriOp?.ChildExpression;

    /// <summary>The node whose namespaces are used, or null.</summary>
    public Expression? NamespaceContextExpr => _namespaceContextOp?.ChildExpression;

    /// <summary>Whether the expression is schema-aware, or null.</summary>
    public Expression? SchemaAwareExpr => _schemaAwareOp?.ChildExpression;

    /// <summary>The parameters given by <c>xsl:with-param</c>.</summary>
    public IReadOnlyList<WithParam>? ActualParams { get; set; }

    /// <summary>Whether a parameter is given by <c>xsl:with-param</c>.</summary>
    /// <param name="name">The parameter's name.</param>
    public bool IsActualParam(StructuredQName name)
    {
        if (ActualParams is not null)
        {
            foreach (var wp in ActualParams)
            {
                if (wp.VariableQName.Equals(name))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>The parameters given by <c>with-params</c> (a map), or null.</summary>
    public Expression? DynamicParams
    {
        get => _dynamicParamsOp?.ChildExpression;
        set
        {
            if (value is null)
            {
                _dynamicParamsOp = null;
            }
            else if (_dynamicParamsOp is null)
            {
                _dynamicParamsOp = new Operand(this, value, OperandRole.SingleAtomic);
            }
            else
            {
                _dynamicParamsOp.ChildExpression = value;
            }
        }
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new EvaluateInstrElaborator();

    private sealed class CacheValue
    {
        public CacheValue(Expression expr, SlotManager slotManager, ICollection<XPathVariable> variables)
        {
            Expr = expr;
            SlotManager = slotManager;
            Variables = variables;
        }

        public Expression Expr { get; }

        public SlotManager SlotManager { get; }

        public ICollection<XPathVariable> Variables { get; }
    }

    // Compiles the expression, as the Java does when it isn't in the cache.
    private CacheValue Compile(IXPathContext context, string exprText, string? baseUri, bool isSchemaAware,
                               INodeInfo? namespaceContextBase, MapItem? dynamicParams, MapItem options)
    {
        var config = context.Configuration;
        var rsc = RetainedStaticContext;
        var version = rsc.PackageData.HostLanguageVersion;
        var env = new IndependentContext(config);
        var controller = context.Controller!;
        env.WarningHandler = (str, code, loc) =>
        {
            var message = "In dynamic expression {" + exprText + "}: " + str;
            controller.ErrorReporter.Report(new XmlProcessingIncident(message, code ?? "", loc ?? Loc.None).AsWarning());
        };
        env.BaseUri = baseUri;
        env.Executable = controller.Executable;
        env.SetXPathLanguageLevel(version == 40 ? 40 : config.XPathVersionForXslt);
        env.DefaultCollationName = rsc.DefaultCollationName;
        if (namespaceContextBase is not null)
        {
            env.SetNamespaces(namespaceContextBase);
        }
        else
        {
            env.SetNamespaceResolver(rsc);
            env.DefaultElementNamespace = rsc.DefaultElementNamespace;
        }
        // Saxon-HE has no imported schema, so a schema-aware expression is compiled as any other.
        _ = isSchemaAware;
        var libraryList0 = ((StylesheetPackage)rsc.PackageData).FunctionLibrary!;
        var libraryList1 = new FunctionLibraryList();
        foreach (var lib in libraryList0.LibraryList)
        {
            if (lib is BuiltInFunctionSet bifs && bifs.Namespace.Equals(NamespaceUri.Fn))
            {
                libraryList1.AddFunctionLibrary(config.GetXPathFunctionSet(version == 40 ? 40 : 31));
            }
            else if (lib is StylesheetFunctionLibrary or ExecutableFunctionLibrary)
            {
                libraryList1.AddFunctionLibrary(new PublicStylesheetFunctionLibrary(lib));
            }
            else
            {
                libraryList1.AddFunctionLibrary(lib);
            }
        }
        env.SetFunctionLibrary(libraryList1);
        if (rsc.DecimalFormatManager is not null)
        {
            env.DecimalFormatManager = rsc.DecimalFormatManager;
        }
        var defaultCollation = options.Get(SvDefaultCollation);
        if (defaultCollation is not null)
        {
            env.DefaultCollationName = defaultCollation.Head()!.StringValue;
        }
        var locals = new HashSet<StructuredQName>();
        if (dynamicParams is not null)
        {
            using var keys = dynamicParams.Keys();
            while (keys.Next() is AtomicValue paramName)
            {
                if (paramName is not QNameValue qnv)
                {
                    var primitiveItemType = paramName.PrimitiveType;
                    var err = new XPathException(
                        "Parameter names supplied to xsl:evaluate must have type xs:QName, not " +
                        primitiveItemType.DisplayName, "XTTE3165");
                    err.IsTypeError = true;
                    throw err;
                }
                env.DeclareVariable(qnv);
                locals.Add(qnv.StructuredQName);
            }
        }
        if (ActualParams is not null)
        {
            foreach (var actualParam in ActualParams)
            {
                var name = actualParam.VariableQName;
                if (locals.Add(name))
                {
                    env.DeclareVariable(name);
                }
            }
        }
        Expression expr;
        try
        {
            expr = ExpressionTool.Make(exprText, env, 0, Tokenizer.EndOfInput);
        }
        catch (XPathException e)
        {
            var err = new XPathException("Static error in XPath expression supplied to xsl:evaluate: " +
                                         e.Message + ". Expression: {" + exprText + "}", "XTDE3160");
            err.SetLocation(Location);
            throw err;
        }
        expr.SetRetainedStaticContext(env.MakeRetainedStaticContext());
        RoleDiagnostic Role() => new(RoleDiagnostic.EvaluateResult, exprText, 0);
        var visitor = ExpressionVisitor.Make(env);
        var tc = config.GetTypeChecker(false);
        expr = tc.StaticTypeCheck(expr, _requiredType, Role, visitor);
        expr = ExpressionTool.ResolveCallsToCurrentFunction(expr);
        ContextItemStaticInfo cit;
        if (ContextItemExpr is not null)
        {
            var allowsEmpty = Sagain.Value.Cardinality.AllowsZero(ContextItemExpr.Cardinality);
            cit = config.MakeContextItemStaticInfo(ContextItemExpr.ItemType,
                                                   allowsEmpty ? Optionality.Optional : Optionality.Required);
        }
        else
        {
            cit = ContextItemStaticInfo.Absent;
        }
        expr = expr.TypeCheck(visitor, cit).Optimize(visitor, cit);
        var slotMap = env.GetStackFrameMap();
        ExpressionTool.AllocateSlots(expr, slotMap.NumberOfVariables, slotMap);
        return new CacheValue(expr, slotMap, env.DeclaredVariables);
    }

    private sealed class EvaluateInstrElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var instr = (EvaluateInstr)Expression;
            var exprTextEval = instr.Xpath.MakeElaborator().ElaborateForString(false);
            var baseUriEval = instr.BaseUriExpr?.MakeElaborator().ElaborateForString(false);
            var contextItemEval = instr.ContextItemExpr!.MakeElaborator().ElaborateForItem();
            var namespaceContextEval = instr.NamespaceContextExpr?.MakeElaborator().ElaborateForItem();
            var schemaAwareEval = instr.SchemaAwareExpr!.MakeElaborator().ElaborateForString(false);
            var dynamicParamsEval = instr.DynamicParams?.MakeElaborator().ElaborateForItem();
            var optionsEval = instr._optionsOp?.ChildExpression.MakeElaborator().ElaborateForItem();
            return context =>
            {
                var config = context.Configuration;
                if (config.DisableXslEvaluate)
                {
                    throw new XPathException("xsl:evaluate has been disabled", "XTDE3175");
                }
                var exprText = exprTextEval(context)!;
                var baseUri = baseUriEval is null ? instr.StaticBaseUriString : Whitespace.Trim(baseUriEval(context) ?? "");
                var focus = contextItemEval(context);
                INodeInfo? namespaceContextBase = null;
                if (namespaceContextEval is not null)
                {
                    namespaceContextBase = (INodeInfo?)namespaceContextEval(context);
                }
                var schemaAwareAttr = Whitespace.Trim(schemaAwareEval(context) ?? "");
                bool isSchemaAware;
                if (schemaAwareAttr is "yes" or "true" or "1")
                {
                    isSchemaAware = true;
                }
                else if (schemaAwareAttr is "no" or "false" or "0")
                {
                    isSchemaAware = false;
                }
                else
                {
                    var err = new XPathException("The schema-aware attribute of xsl:evaluate must be yes|no|true|false|0|1", "XTDE0030");
                    err.SetLocation(instr.Location);
                    err.MaybeSetContext(context);
                    throw err;
                }
                var cacheKey = (exprText, baseUri, isSchemaAware, namespaceContextBase);
                var controller = context.Controller!;
                CacheValue? cached = null;
                LFUCache<(string, string?, bool, INodeInfo?), CacheValue> cache;
                lock (controller)
                {
                    if (controller.GetUserData(instr.Location, "xsl:evaluate") is LFUCache<(string, string?, bool, INodeInfo?), CacheValue> c)
                    {
                        cache = c;
                        cached = cache.Get(cacheKey);
                    }
                    else
                    {
                        cache = new LFUCache<(string, string?, bool, INodeInfo?), CacheValue>(100);
                        controller.SetUserData(instr.Location, "xsl:evaluate", cache);
                    }
                }
                MapItem? dynamicParams = null;
                if (dynamicParamsEval is not null)
                {
                    dynamicParams = (MapItem?)dynamicParamsEval(context);
                }
                if (cached is null)
                {
                    var options = optionsEval is null ? EmptyMap.Instance40 : (MapItem)optionsEval(context)!;
                    cached = instr.Compile(context, exprText, baseUri, isSchemaAware, namespaceContextBase, dynamicParams, options);
                    lock (controller)
                    {
                        cache.Put(cacheKey, cached);
                    }
                }
                var expr = cached.Expr;
                var slotMap = cached.SlotManager;
                var c2 = context.NewContext();
                c2.CurrentIterator = focus is null ? null : new ManualIterator(focus);
                c2.OpenStackFrame(slotMap);
                if (instr.ActualParams is not null)
                {
                    foreach (var actualParam in instr.ActualParams)
                    {
                        var variableQName = actualParam.VariableQName;
                        if (dynamicParams is not null && dynamicParams.Get(new QNameValue(variableQName, BuiltInAtomicType.QName)) is not null)
                        {
                            continue;
                        }
                        var slot = IndexOf(slotMap.VariableMap, variableQName);
                        c2.SetLocalVariable(slot, actualParam.GetSelectValue(context));
                    }
                }
                if (dynamicParams is not null)
                {
                    foreach (var kvp in dynamicParams.KeyValuePairs())
                    {
                        var paramName = (QNameValue)kvp.Key;
                        var slot = IndexOf(slotMap.VariableMap, paramName.StructuredQName);
                        if (slot >= 0)
                        {
                            c2.SetLocalVariable(slot, kvp.Value);
                        }
                    }
                }
                foreach (var v in cached.Variables)
                {
                    var name = v.VariableQName;
                    bool NameMatch(Expression e) =>
                        e is LocalVariableReference lvr && lvr.VariableName.Equals(name) && lvr.Binding is XPathVariable;
                    if (dynamicParams is not null && dynamicParams.Get(new QNameValue(name, BuiltInAtomicType.QName)) is null &&
                        !instr.IsActualParam(name) &&
                        ExpressionTool.Contains(expr, false, NameMatch))
                    {
                        throw new XPathException("No value has been supplied for variable " + name.DisplayName, "XPST0008");
                    }
                }
                // The new error is thrown after the catch block, not in it (StackGuard). A stack
                // overflow keeps its own message, and stays the kind of error that xsl:try doesn't catch.
                XPathException error;
                try
                {
                    return expr.Iterate(c2);
                }
                catch (XPathException err) when (err is not XPathException.StackOverflow)
                {
                    error = err;
                }
                var e2 = error.WithMessage("Dynamic error in expression {" + exprText + "} called using xsl:evaluate");
                e2.SetLocation(instr.Location);
                throw e2;
            };
        }

        private static int IndexOf(IReadOnlyList<StructuredQName> list, StructuredQName name)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].Equals(name))
                {
                    return i;
                }
            }
            return -1;
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("evaluate", this);
        if (!SequenceType.AnySequence.Equals(_requiredType))
        {
            output.EmitAttribute("as", _requiredType.ToAlphaCode());
        }
        if (DefaultXPathNamespace is not null)
        {
            output.EmitAttribute("dxns", DefaultXPathNamespace.ToString());
        }
        output.SetChildRole("xpath");
        Xpath.Export(output);
        if (ContextItemExpr is not null)
        {
            output.SetChildRole("cxt");
            ContextItemExpr.Export(output);
        }
        if (BaseUriExpr is not null)
        {
            output.SetChildRole("baseUri");
            BaseUriExpr.Export(output);
        }
        if (NamespaceContextExpr is not null)
        {
            output.SetChildRole("nsCxt");
            NamespaceContextExpr.Export(output);
        }
        if (SchemaAwareExpr is not null)
        {
            output.SetChildRole("sa");
            SchemaAwareExpr.Export(output);
        }
        if (_optionsOp is not null)
        {
            output.SetChildRole("options");
            _optionsOp.ChildExpression.Export(output);
        }
        WithParam.ExportParameters(ActualParams, output, false);
        if (_dynamicParamsOp is not null)
        {
            output.SetChildRole("wp");
            _dynamicParamsOp.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
