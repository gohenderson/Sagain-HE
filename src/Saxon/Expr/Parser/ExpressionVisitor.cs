// Ported from net/sf/saxon/expr/parser/ExpressionVisitor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;

namespace Sagain.Expr.Parser;

/// <summary>
/// Walks an expression tree to type-check and optimize it, carrying the static context and
/// guarding against too deep a recursion.
/// </summary>
/// <remarks>
/// Not ported: the
/// target edition (<c>getTargetEdition</c>) and the schema for type checking
/// (<c>setSchemaForTypeChecking</c>, <c>getSchemaForTypeChecking</c>): Saxon-EE.
/// </remarks>
internal class ExpressionVisitor
{
    private const int MaxDepth = 500;
    private IStaticContext? _staticContext;
    private int _depth;
    private Optimizer? _optimizer;

    /// <summary>A visitor for a configuration.</summary>
    /// <param name="config">The configuration.</param>
    public ExpressionVisitor(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>The static context.</summary>
    public IStaticContext StaticContext
    {
        get => _staticContext ?? throw new InvalidOperationException("No static context");
        set => _staticContext = value;
    }

    /// <summary>A visitor for a static context.</summary>
    /// <param name="env">The static context.</param>
    public static ExpressionVisitor Make(IStaticContext env)
    {
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        return new ExpressionVisitor(env.Configuration) { StaticContext = env };
    }

    /// <summary>Reports a warning, unless warnings are suppressed.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The warning's code, or null.</param>
    /// <param name="locator">Where, or null.</param>
    public void IssueWarning(string message, string? errorCode, ILocation? locator)
    {
        if (!IsSuppressWarnings)
        {
            StaticContext.IssueWarning(message, errorCode, locator);
        }
    }

    /// <summary>
    /// Makes a dynamic context for evaluating constant subexpressions early.
    /// </summary>
    /// <returns>A dynamic evaluation context.</returns>
    public IXPathContext MakeDynamicContext() => StaticContext.MakeEarlyEvaluationContext();

    /// <summary>The optimizer, with the static context's optimizer options.</summary>
    public Optimizer ObtainOptimizer() =>
        _optimizer ??= Configuration.ObtainOptimizer(StaticContext.OptimizerOptions);

    /// <summary>Whether optimizing for streaming.</summary>
    public bool IsOptimizeForStreaming { get; set; }

    /// <summary>Whether optimizing for pattern matching.</summary>
    public bool IsOptimizeForPatternMatching { get; set; }

    /// <summary>Whether optimizing for export.</summary>
    public bool IsOptimizeForExport { get; set; }

    /// <summary>Goes one level deeper; false if that's too deep (more than 500 levels).</summary>
    public bool IncrementAndTestDepth() => _depth++ < MaxDepth;

    /// <summary>Comes back one level.</summary>
    public void DecrementDepth() => _depth--;

    /// <summary>Whether warnings are suppressed.</summary>
    public bool IsSuppressWarnings { get; set; }

    /// <summary>Whether functions are being inlined.</summary>
    public bool IsInliningFunctions { get; set; }
}
