// Ported from net/sf/saxon/expr/DraftFunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Hof;
using Sagain.Om;
using Sagain.Query;
using Sagain.Trace;
using Sagain.Trans;

namespace Sagain.Expr;

/// <summary>
/// A function call in XQuery, before it's bound: a call may come before the function is
/// declared, so it's bound when the expression is simplified, once the whole query is parsed.
/// </summary>
/// <remarks>
/// Not ported: keyword arguments and default values for parameters (XPath 4.0).
/// </remarks>
internal class DraftFunctionCall : DraftExpression
{
    private readonly string _lexicalName;
    private readonly QueryModule _queryModule;
    private readonly Operand[] _operanda;

    /// <summary>A function call to bind later.</summary>
    /// <param name="lexicalName">The function's name, as written.</param>
    /// <param name="queryModule">The module the call is in.</param>
    /// <param name="arguments">The arguments.</param>
    public DraftFunctionCall(string lexicalName, QueryModule queryModule, Expression[] arguments)
    {
        _lexicalName = lexicalName ?? throw new ArgumentNullException(nameof(lexicalName));
        _queryModule = queryModule ?? throw new ArgumentNullException(nameof(queryModule));
        _operanda = new Operand[(arguments ?? throw new ArgumentNullException(nameof(arguments))).Length];
        var i = 0;
        foreach (var arg in arguments)
        {
            _operanda[i++] = new Operand(this, arg, OperandRole.Navigate);
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operanda;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnUserFunctions;

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => false; // we don't actually know yet

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var a2 = new Expression[_operanda.Length];
        var i = 0;
        foreach (var operand in _operanda)
        {
            a2[i++] = operand.ChildExpression.Copy(rebindings);
        }
        return new DraftFunctionCall(_lexicalName, _queryModule, a2);
    }

    private Expression[] GetArguments()
    {
        var a2 = new Expression[_operanda.Length];
        var i = 0;
        foreach (var operand in _operanda)
        {
            a2[i++] = operand.ChildExpression;
        }
        return a2;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => throw CannotExecute();

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => throw CannotExecute();

    /// <inheritdoc/>
    public override string ExpressionName => _lexicalName;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => throw CannotExecute();

    private InvalidOperationException CannotExecute() =>
        new("Internal error. Function call " + ToShortString() + " has not been resolved.");

    /// <summary>Binds the call to its function, now that every function is declared.</summary>
    /// <returns>The function call.</returns>
    /// <exception cref="XPathException">XPST0017: there's no such function.</exception>
    public override Expression Simplify()
    {
        SimplifyChildren();
        StructuredQName qName;
        var arity = _operanda.Length;
        var lib = _queryModule.FunctionLibrary;
        var defaultFunctionNamespace = _queryModule.DefaultFunctionNamespace;
        if (NameChecker.IsValidNCName(_lexicalName))
        {
            if (_queryModule.XPathVersion >= 40)
            {
                var sn = new SymbolicName.F(new StructuredQName("", NamespaceUri.Null, _lexicalName), arity);
                qName = lib.GetFunctionItem(sn, _queryModule) is not null
                    ? sn.ComponentName
                    : new StructuredQName("", defaultFunctionNamespace, _lexicalName);
            }
            else
            {
                qName = new StructuredQName("", defaultFunctionNamespace, _lexicalName);
            }
        }
        else
        {
            var qp = new QNameParser(RetainedStaticContext)
                .WithAcceptEQName(true, _queryModule.XPathVersion)
                .WithUnescaper(new XQueryParser.Unescaper(_queryModule.Configuration.ValidCharacterChecker).Unescape);
            qName = qp.Parse(_lexicalName, NamespaceUri.Null);
        }
        if (_queryModule.Configuration.IsDisabledFunction(qName))
        {
            throw new XPathException("Function " + qName.EQName + " has been disabled in this Saxon Configuration", "XPST0017")
                .WithLocation(Location);
        }
        var functionName = new SymbolicName.F(qName, arity);
        return MakeFunctionCall(lib, functionName);
    }

    private Expression MakeFunctionCall(IFunctionLibrary lib, SymbolicName.F functionName)
    {
        var reasons = new List<string>();
        var args = GetArguments();
        var exp = lib.Bind(functionName, args, null, _queryModule, reasons);
        if (exp is null)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("Cannot find a ").Append(args.Length).Append("-argument function named ")
              .Append(functionName.ComponentName.EQName).Append("()");
            foreach (var reason in reasons)
            {
                sb.Append(". ").Append(reason);
            }
            throw new XPathException(sb.ToString(), "XPST0017").AsStaticError();
        }
        if (exp is FunctionCall fc)
        {
            for (var i = 0; i < fc.Arity; i++)
            {
                if (fc.GetArg(i) is DefaultedArgumentExpression)
                {
                    if (fc is SystemFunctionCall sfc)
                    {
                        var def = sfc.TargetFunction.Details.GetDefaultValueExpression(i);
                        fc.SetArg(i, def is null ? Literal.MakeEmptySequence() : def()!);
                    }
                    else
                    {
                        // The Java fills in user functions' defaults (XQuery 4.0) when it binds.
                        throw new NotSupportedException();
                    }
                }
                fc.AdoptChildExpression(fc.GetArg(i));
            }
            if (HasPlaceholders())
            {
                var sn2 = new SymbolicName.F(functionName.ComponentName, fc.Arity);
                var functionItem = lib.GetFunctionItem(sn2, _queryModule)!;
                return new DynamicPartialApply(new FunctionLiteral(functionItem), fc.GetArguments());
            }
        }
        else if (HasPlaceholders())
        {
            var functionItem = lib.GetFunctionItem(functionName, _queryModule)!;
            return new DynamicPartialApply(new FunctionLiteral(functionItem), GetArguments());
        }
        exp.SetRetainedStaticContext(RetainedStaticContext);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    private bool HasPlaceholders()
    {
        foreach (var op in _operanda)
        {
            if (op.ChildExpression is PlaceHolder)
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => throw CannotExecute();
}
