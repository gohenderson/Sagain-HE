// Ported from net/sf/saxon/sxpath/XPathEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Functions.Registry;
using Saxon.Pattern;
using Saxon.Trans;
using Saxon.Type.GNode;

namespace Saxon.Sxpath;

/// <summary>
/// Compiles free-standing XPath expressions, with an <see cref="IndependentContext"/> as their
/// static context.
/// </summary>
/// <remarks>
/// Not yet ported: the executable's library of user functions.
/// </remarks>
public class XPathEvaluator
{
    /// <summary>Creates an evaluator.</summary>
    /// <param name="config">The configuration.</param>
    public XPathEvaluator(Configuration config)
    {
        StaticContext = new IndependentContext(config);
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration => StaticContext.Configuration;

    /// <summary>The static context, which can be changed before compiling.</summary>
    public IndependentContext StaticContext { get; set; }

    /// <summary>Compiles an expression.</summary>
    /// <param name="expression">The expression's text.</param>
    /// <returns>The compiled expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public XPathExpression CreateExpression(string expression)
    {
        var config = Configuration;
        var exec = new Executable(config);
        var pack = StaticContext.PackageData;
        exec.TopLevelPackage = pack;
        exec.IsSchemaAware = pack.IsSchemaAware;
        exec.HostLanguage = HostLanguage.XPATH;
        var version = pack.HostLanguageVersion;

        // Make the function library that's available at run-time (e.g. for function-lookup()).
        // This includes all user-defined functions regardless of which module they are in
        var userlib = exec.FunctionLibrary;
        var lib = new FunctionLibraryList();
        lib.AddFunctionLibrary(config.GetXPathFunctionSet(version));
        lib.AddFunctionLibrary(config.GetBuiltInExtensionLibraryList(version));
        lib.AddFunctionLibrary(new ConstructorFunctionLibrary(config));
        lib.AddFunctionLibrary(config.IntegratedFunctionLibrary);
        if (userlib is not null)
        {
            lib.AddFunctionLibrary(userlib);
        }
        exec.FunctionLibrary = lib;

        var exp = ExpressionTool.Make(expression, StaticContext, 0, Tokenizer.EndOfInput);
        var rsc = StaticContext.MakeRetainedStaticContext();
        exp.SetRetainedStaticContext(rsc);
        var visitor = ExpressionVisitor.Make(StaticContext);
        var contextItemType = StaticContext.RequiredContextItemType;
        var cit = config.MakeContextItemStaticInfo(contextItemType, Optionality.Optional);
        cit.IsParentless = StaticContext.IsContextItemParentless;
        exp = exp.TypeCheck(visitor, cit);
        exp.SetRetainedStaticContext(rsc);
        var opt = config.ObtainOptimizer();
        if (opt.IsOptionSet(OptimizerOptions.Miscellaneous))
        {
            exp = exp.Optimize(visitor, cit);
            exp.SetRetainedStaticContext(rsc);
        }
        if (opt.IsOptionSet(OptimizerOptions.LoopLifting))
        {
            exp.ParentExpression = null;
            exp = LoopLifter.Process(exp, visitor, cit);
            exp.SetRetainedStaticContext(rsc);
        }
        exp = PostProcess(exp, visitor, cit);
        exp.SetRetainedStaticContext(rsc);
        var map = StaticContext.GetStackFrameMap();
        var numberOfExternalVariables = map.NumberOfVariables;
        ExpressionTool.AllocateSlots(exp, numberOfExternalVariables, map);
        var xpe = new XPathExpression(StaticContext, exp, exec);
        xpe.SetStackFrameMap(map, numberOfExternalVariables);
        return xpe;
    }

    /// <summary>Compiles an XSLT pattern, for testing whether an item matches it: the
    /// expression's effective boolean value says whether the context item matches.</summary>
    /// <param name="pattern">The pattern's text.</param>
    /// <returns>The compiled pattern.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public XPathExpression CreatePattern(string pattern)
    {
        var config = Configuration;
        var exec = new Executable(config);
        var pat = MatchPattern.Make(pattern, StaticContext, new PackageData(config));
        var visitor = ExpressionVisitor.Make(StaticContext);
        pat.TypeCheck(visitor, config.MakeContextItemStaticInfo(AnyXNodeType.Instance, Optionality.Optional));
        var map = StaticContext.GetStackFrameMap();
        var slots = map.NumberOfVariables;
        slots = pat.AllocateSlots(map, slots);
        var xpe = new XPathExpression(StaticContext, pat, exec);
        xpe.SetStackFrameMap(map, slots);
        return xpe;
    }

    /// <summary>Lets a subclass change the expression after optimization.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="cit">The context item's static type.</param>
    /// <returns>The expression to use.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression PostProcess(Expression exp, ExpressionVisitor visitor, ContextItemStaticInfo cit) => exp;
}
