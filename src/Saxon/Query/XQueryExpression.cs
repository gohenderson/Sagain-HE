// Ported from net/sf/saxon/query/XQueryExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Query;

/// <summary>
/// A compiled query, ready to run (any number of times, in any threads) with a
/// <see cref="DynamicQueryContext"/>.
/// </summary>
/// <remarks>
/// <see cref="Run"/> sends the result to a receiver; the API's destinations make the
/// serializer that the Java's <c>run</c> makes from a JAXP <c>Result</c>
/// (Java override not needed: <c>validateOutputProperties</c>, <c>closeStreamIfNecessary</c>, the API does it). The pull and push
/// evaluators are made by <see cref="Iterator"/> and <see cref="Run"/>
/// (Java override not needed: <c>makePullEvaluator</c>, <c>makePushEvaluator</c>, <c>processQuery</c>, done there), and
/// <see cref="Expression"/> stands for <c>getChildExpression</c> and <c>setChildExpression</c> (Java override not needed: <c>getChildExpression</c>, <c>setChildExpression</c>, the property).
/// Not ported: <c>evaluate</c> and <c>evaluateSingle</c>, which convert the items to Java
/// objects (<see cref="Iterator"/> gives the items); streaming (<c>runStreamed</c>) and XQuery
/// Update (<c>runUpdate</c>), which need Saxon-EE; the <c>ErrorReportingIterator</c> (its <c>next</c> and <c>close</c>), which reports
/// an error in the result to the error reporter before throwing it (errors are thrown);
/// <c>explainPathMap</c>; and <c>getExternalVariableNames</c>, which nothing calls:
/// it lists the slots of the query body's stack frame, which hold its local variables (the
/// external variables are global variables).
/// </remarks>
internal class XQueryExpression : ILocation, Trace.ITraceableComponent
{
    private readonly object _lock = new();
    private readonly Executable _executable;
    private readonly QueryModule _mainModule;
    private volatile PullEvaluator? _pullEvaluator;
    private volatile Expr.Elab.PushEvaluator? _pushEvaluator;

    /// <summary>Compiles the body of a query, once its prolog is compiled.</summary>
    /// <param name="exp">The query body, as parsed.</param>
    /// <param name="mainModule">The main module.</param>
    /// <exception cref="XPathException">A static error.</exception>
    public XQueryExpression(Expression exp, QueryModule mainModule)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        _mainModule = mainModule ?? throw new ArgumentNullException(nameof(mainModule));
        var exec = mainModule.Executable!;
        var config = mainModule.Configuration;
        StackFrameMap = new SlotManager();
        _executable = exec;
        exp.SetRetainedStaticContext(mainModule.MakeRetainedStaticContext());
        var visitor = ExpressionVisitor.Make(mainModule);
        var optimizer = visitor.ObtainOptimizer();
        var e2 = exp.Simplify();
        if (e2 != exp)
        {
            ExpressionTool.CopyLocationInfo(exp, e2);
            e2.ParentExpression = null;
            exp = e2;
        }
        // The Java checks here for updating subexpressions (XQuery Update).
        var contextReq = exec.GlobalContextRequirement;
        var req = contextReq is null ? SequenceType.SingleItem : contextReq.RequiredSequenceType;
        var cit = new ContextItemStaticInfo(req, Optionality.Optional);
        e2 = exp.TypeCheck(visitor, cit);
        if (e2 != exp)
        {
            e2.SetRetainedStaticContext(exp.RetainedStaticContext);
            e2.ParentExpression = null;
            exp = e2;
        }
        if (optimizer.IsOptionSet(OptimizerOptions.Miscellaneous))
        {
            e2 = exp.Optimize(visitor, cit);
            if (e2 != exp)
            {
                e2.SetRetainedStaticContext(exp.RetainedStaticContext);
                e2.ParentExpression = null;
                exp = e2;
            }
        }
        if (optimizer.IsOptionSet(OptimizerOptions.LoopLifting))
        {
            e2 = LoopLifter.Process(exp, visitor, cit);
            if (e2 != exp)
            {
                e2.SetRetainedStaticContext(exp.RetainedStaticContext);
                e2.ParentExpression = null;
                exp = e2;
            }
        }
        ExpressionTool.AllocateSlots(exp, 0, StackFrameMap);
        foreach (var variable in PackageData.GlobalVariableList)
        {
            var top = variable.Body;
            if (top is not null)
            {
                e2 = top.Simplify();
                if (top != e2)
                {
                    variable.Body = e2;
                    ExpressionTool.CopyLocationInfo(top, e2);
                }
            }
        }
        mainModule.GlobalFunctionLibrary.FixupGlobalFunctions(mainModule);
        Expression = exp;
        _executable.Configuration = config;
    }

    /// <summary>The compiled body of the query.</summary>
    public Expression Expression { get; private set; }

    /// <summary>The compiled body of the query; a code injector replaces it.</summary>
    public Expression? Body
    {
        get => Expression;
        set => Expression = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Null: a query has no name.</summary>
    public StructuredQName? ObjectName => null;

    /// <summary>"query", for traces.</summary>
    public string TracingTag => "query";

    /// <summary>The location: the query itself.</summary>
    public ILocation Location => this;

    /// <summary>Has no properties to give a trace listener.</summary>
    /// <param name="consumer">Takes each property.</param>
    public void GatherProperties(Action<string, object?> consumer)
    {
    }

    /// <summary>The package data of the main module.</summary>
    public PackageData PackageData => _mainModule.PackageData;

    /// <summary>The configuration.</summary>
    public Configuration Configuration => _mainModule.Configuration;

    /// <summary>Whether the query (its body or a global variable) uses the context item.</summary>
    public bool UsesContextItem
    {
        get
        {
            if (ExpressionTool.DependsOnFocus(Expression))
            {
                return true;
            }
            foreach (var v in PackageData.GlobalVariableList)
            {
                var select = v.Body;
                if (select is not null && ExpressionTool.DependsOnFocus(select))
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>Whether this is an updating query (never: XQuery Update needs Saxon-EE).</summary>
    public static bool IsUpdateQuery => false;

    /// <summary>The slots of the local variables of the query body.</summary>
    public SlotManager StackFrameMap { get; }

    /// <summary>The main module.</summary>
    public QueryModule MainModule => _mainModule;

    /// <summary>The executable.</summary>
    public Executable Executable => _executable;

    /// <summary>Runs the query, giving an iterator over its result.</summary>
    /// <param name="env">The dynamic context.</param>
    /// <returns>The items.</returns>
    /// <exception cref="XPathException">A dynamic error, raised while starting; later errors are raised by the iterator.</exception>
    public ISequenceIterator Iterator(DynamicQueryContext env)
    {
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        if (!env.Configuration.IsCompatible(_executable.Configuration))
        {
            throw new XPathException("The query must be compiled and executed under the same Configuration", "SXXP0004");
        }
        var controller = NewController(env);
        var context = InitialContext(controller);
        if (controller.TraceListener is not null)
        {
            controller.PreEvaluateGlobals(context);
        }
        context.OpenStackFrame(StackFrameMap);
        return GetExpressionIterator(context);
    }

    /// <summary>Runs the query, sending its result to a receiver, which it opens and closes.</summary>
    /// <param name="env">The dynamic context.</param>
    /// <param name="result">The receiver.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    /// <remarks>The Java's <c>run</c> also takes a JAXP <c>Result</c> and output properties to
    /// make a serializer; the API's destinations do that here.</remarks>
    public void Run(DynamicQueryContext env, Event.IReceiver result)
    {
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        if (result is null)
        {
            throw new ArgumentNullException(nameof(result));
        }
        if (!env.Configuration.IsCompatible(_executable.Configuration))
        {
            throw new XPathException("The query must be compiled and executed under the same Configuration", "SXXP0004");
        }
        var controller = NewController(env);
        controller.OpenTraceEpisode();
        var context = InitialContext(controller);
        if (controller.TraceListener is not null)
        {
            controller.PreEvaluateGlobals(context);
        }
        context.OpenStackFrame(StackFrameMap);
        var dest = new Event.ComplexContentOutputter(result);
        dest.Open();
        try
        {
            if (_pushEvaluator is null)
            {
                lock (_lock)
                {
                    _pushEvaluator ??= Expression.MakeElaborator().ElaborateForPush();
                }
            }
            Expr.Expression.DispatchTailCall(_pushEvaluator(dest, context));
        }
        catch (XPathException err)
        {
            controller.ReportFatalError(err);
            throw;
        }
        finally
        {
            controller.CloseTraceEpisode();
            dest.Close();
        }
    }

    /// <summary>Evaluates the query body with the context made for it.</summary>
    /// <param name="context">The dynamic context.</param>
    protected ISequenceIterator GetExpressionIterator(IXPathContext context)
    {
        if (_pullEvaluator is null)
        {
            lock (_lock)
            {
                _pullEvaluator ??= Expression.MakeElaborator().ElaborateForPull();
            }
        }
        return _pullEvaluator(context);
    }

    /// <summary>Makes the context the query body is evaluated in, with the global context item as its focus.</summary>
    /// <param name="controller">The controller.</param>
    protected static XPathContextMajor InitialContext(Controller controller)
    {
        if (controller is null)
        {
            throw new ArgumentNullException(nameof(controller));
        }
        var contextValue = controller.GlobalContextValue;
        var context = controller.NewXPathContext();
        if (contextValue is not null)
        {
            // The Java wraps a context value that isn't one item in a Parcel (XQuery 4.0).
            var contextItem = contextValue.Head()!;
            context.CurrentIterator = new ManualIterator(contextItem);
            controller.SetGlobalContextItem(contextItem);
        }
        return context;
    }

    /// <summary>Makes a controller to run the query, set up from a dynamic context.</summary>
    /// <param name="env">The dynamic context.</param>
    /// <exception cref="XPathException">The dynamic context's values are wrong.</exception>
    public Controller NewController(DynamicQueryContext env)
    {
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        var controller = new Controller(_executable.Configuration, _executable);
        env.InitializeController(controller);
        return controller;
    }

    /// <inheritdoc/>
    public string? PublicId => null;

    /// <inheritdoc/>
    public string? SystemId => _mainModule.SystemId;

    /// <inheritdoc/>
    public int LineNumber => -1;

    /// <inheritdoc/>
    public int ColumnNumber => -1;

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;

    /// <summary>The host language.</summary>
    public static HostLanguage HostLanguage => HostLanguage.XQUERY;

    /// <summary>Writes the compiled query to an expression presenter, as XML, and closes it.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void Explain(ExpressionPresenter output)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        output.StartElement("query");
        _mainModule.PackageData.KeyManager.ExportKeys(output, null);
        _executable.ExplainGlobalVariables(output);
        _mainModule.ExplainGlobalFunctions(output);
        output.StartElement("body");
        Expression.Export(output);
        output.EndElement();
        output.EndElement();
        output.Close();
    }
}
