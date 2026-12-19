// Ported from net/sf/saxon/functions/FunctionAvailable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Style;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>XSLT's <c>function-available()</c>.</summary>
internal class FunctionAvailable : SystemFunction
{
    /// <summary>
    /// Makes the call. A stylesheet that asks whether functions are available keeps its unused
    /// functions, since a dynamic call might need them.
    /// </summary>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (RetainedStaticContext.PackageData is StylesheetPackage pack)
        {
            pack.SetRetainUnusedFunctions();
        }
        return base.MakeFunctionCall(arguments);
    }

    /// <summary>A literal answer, when the arguments are literals.</summary>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0] is Literal && (arguments.Length == 1 || arguments[1] is Literal))
        {
            var lexicalQName = ((StringLiteral)arguments[0]).Stringify();
            var env = visitor.StaticContext;
            var b = false;
            var qp = new QNameParser(RetainedStaticContext)
                .WithAcceptEQName(true, env.XPathVersion)
                .WithErrorOnBadSyntax("XTDE1400")
                .WithErrorOnUnresolvedPrefix("XTDE1400");
            var functionName = qp.Parse(lexicalQName, env.DefaultFunctionNamespace);
            if (env.Configuration.IsDisabledFunction(functionName))
            {
                return Literal.MakeLiteral(BooleanValue.False);
            }
            var minArity = 0;
            var maxArity = 20;
            if (Arity == 2)
            {
                if (arguments[1].EvaluateItem(env.MakeEarlyEvaluationContext()) is NumericValue arg2)
                {
                    minArity = (int)arg2.ToLong();
                    maxArity = minArity;
                }
            }
            for (var i = minArity; i <= maxArity; i++)
            {
                if (env.FunctionLibrary.IsAvailable(new SymbolicName.F(functionName, i), env.XPathVersion))
                {
                    b = true;
                    break;
                }
            }
            return Literal.MakeLiteral(BooleanValue.Get(b));
        }
        return null;
    }

    private bool IsFunctionAvailable(string lexicalName, RetainedStaticContext rsc, int arity, IXPathContext context)
    {
        if (arity == -1)
        {
            for (var i = 0; i < 20; i++)
            {
                if (IsFunctionAvailable(lexicalName, rsc, i, context))
                {
                    return true;
                }
            }
            return false;
        }
        StructuredQName qName;
        try
        {
            qName = NameChecker.IsValidNCName(lexicalName)
                ? new StructuredQName("", NamespaceUri.Fn, lexicalName)
                : StructuredQName.FromLexicalQName(lexicalName, false, StructuredQName.Qupl, RetainedStaticContext);
        }
        catch (XPathException e) when (StackGuard.PassOn(e.WithErrorCode("XTDE1400").WithXPathContext(context)))
        {
            throw;
        }
        if (context.Configuration.IsDisabledFunction(qName))
        {
            return false;
        }
        var lib = context.Controller?.Executable?.FunctionLibrary
                  ?? throw new XPathException("function-available() needs a stylesheet's function library", "XTDE1400", context);
        return lib.IsAvailable(new SymbolicName.F(qName, arity), rsc.PackageData.HostLanguageVersion);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var lexicalQName = arguments[0].Head()!.StringValue;
        var arity = -1;
        if (arguments.Length == 2 && arguments[1].Head() is NumericValue arg2)
        {
            arity = (int)arg2.ToLong();
        }
        return BooleanValue.Get(IsFunctionAvailable(lexicalQName, RetainedStaticContext, arity, context));
    }
}
