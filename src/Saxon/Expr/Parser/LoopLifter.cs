// Ported from net/sf/saxon/expr/parser/LoopLifter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Runtime.CompilerServices;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Parser;

/// <summary>
/// Loop lifting: moves a subexpression that doesn't depend on a loop out of it, binding its
/// value to a variable, so that it's evaluated once.
/// </summary>
/// <remarks>Trace messages go to <see cref="Configuration.Logger"/>.</remarks>
internal sealed class LoopLifter
{
    /// <summary>Lifts what can be lifted out of loops in an expression.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <returns>The expression, rewritten (and optimized again) if anything was lifted.</returns>
    public static Expression Process(Expression exp, ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (exp is Literal or VariableReference)
        {
            return exp;
        }
        var lifter = new LoopLifter(exp, visitor.Configuration, visitor.IsOptimizeForStreaming);
        var rsc = exp.RetainedStaticContext;
        lifter.GatherInfo(exp);
        lifter.LoopLift(exp);
        lifter.Root.SetRetainedStaticContext(rsc);
        lifter.Root.ParentExpression = null;
        if (lifter._changed)
        {
            ExpressionTool.ResetPropertiesWithinSubtree(lifter.Root);
            var e2 = lifter.Root.Optimize(visitor, contextInfo);
            e2.ParentExpression = null;
            return e2;
        }
        return lifter.Root;
    }

    private readonly Configuration _config;
    private int _sequence;
    private bool _changed;
    private readonly bool _tracing;
    private readonly bool _streaming;

    private sealed class ExpInfo
    {
        public int LoopLevel;
        public bool MultiThreaded;
        public HashSet<Expression>? Dependees;
    }

    // Keyed by identity, as the Java's IdentityHashMap is.
    private readonly Dictionary<Expression, ExpInfo> _expInfoMap = new(ReferenceComparer.Instance);

    /// <summary>Creates a loop lifter for an expression.</summary>
    /// <param name="root">The expression.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="streaming">Whether optimizing for streaming.</param>
    public LoopLifter(Expression root, Configuration config, bool streaming)
    {
        Root = root ?? throw new ArgumentNullException(nameof(root));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _tracing = config.TraceOptimizerDecisions;
        _streaming = streaming;
    }

    /// <summary>The expression, as rewritten so far.</summary>
    public Expression Root { get; private set; }

    /// <summary>Records, for each subexpression, how deep in loops it is and what it depends on.</summary>
    /// <param name="exp">The expression.</param>
    public void GatherInfo(Expression exp) => GatherInfo(exp, 0, 0, false);

    private void GatherInfo(Expression exp, int level, int loopLevel, bool multiThreaded)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, exp.Location);
        var info = new ExpInfo { LoopLevel = loopLevel, MultiThreaded = multiThreaded };
        _expInfoMap[exp] = info;
        var scope = exp.ScopingExpression;
        if (scope is not null)
        {
            MarkDependencies(exp, scope);
        }
        var threaded = multiThreaded || exp.IsMultiThreaded(_config);
        // Don't loop-lift out of a conditional, because it can lead to type errors,
        // or out of a try/catch, because it can lead to errors not being caught
        var choose = GetContainingConditional(exp);
        if (choose is not null)
        {
            MarkDependencies(exp, choose);
        }
        foreach (var o in exp.Operands())
        {
            if (o.ChildExpression.ParentExpression != exp)
            {
                throw new InvalidOperationException("Bad parent pointer in expression tree at: " + exp);
            }
            GatherInfo(o.ChildExpression, level + 1, o.IsEvaluatedRepeatedly ? loopLevel + 1 : loopLevel, threaded);
        }
    }

    private static Expression? GetContainingConditional(Expression exp)
    {
        var parent = exp.ParentExpression;
        while (parent is not null)
        {
            if (parent is IConditionalInstruction)
            {
                var o = ExpressionTool.FindOperand(parent, exp) ?? throw new InvalidOperationException("Child not found among its parent's operands");
                if (o.OperandRole.IsInChoiceGroup)
                {
                    return parent;
                }
            }
            else if (parent is TryCatch)
            {
                return parent;
            }
            exp = parent;
            parent = parent.ParentExpression;
        }
        return null;
    }

    private bool MayReturnStreamedNodes(Expression exp) =>
        // bug 3465: expressions returning streamed nodes cannot be loop-lifted,
        // because such nodes must not be bound to a variable
        _streaming && !exp.ItemType.UType.Intersection(UType.XNode).Equals(UType.Void);

    private void MarkDependencies(Expression exp, Expression? variableSetter)
    {
        if (variableSetter is not null)
        {
            var parent = exp;
            while (parent is not null && parent != variableSetter)
            {
                var parentInfo = _expInfoMap[parent];
                parentInfo.Dependees ??= new HashSet<Expression>(ReferenceComparer.Instance);
                parentInfo.Dependees.Add(variableSetter);
                parent = parent.ParentExpression;
            }
        }
    }

    private void LoopLift(Expression exp)
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, exp.Location);
        var info = _expInfoMap[exp];
        if (!info.MultiThreaded)
        {
            if (info.LoopLevel > 0 && exp.NetCost > 0)
            {
                if (info.Dependees is null && exp.IsLiftable(_streaming) && !MayReturnStreamedNodes(exp))
                {
                    Root = Lift(exp, Root);
                }
                else
                {
                    var child = exp;
                    var expInfo = _expInfoMap[exp];
                    var parent = exp.ParentExpression;
                    while (parent is not null)
                    {
                        if (expInfo.Dependees is not null && expInfo.Dependees.Contains(parent))
                        {
                            var childInfo = _expInfoMap[child];
                            if (expInfo.LoopLevel != childInfo.LoopLevel)
                            {
                                var o = ExpressionTool.FindOperand(parent, child)!;
                                if (exp.IsLiftable(_streaming) && child is not PseudoExpression && !o.OperandRole.IsConstrainedClass)
                                {
                                    var lifted = Lift(exp, child);
                                    o.ChildExpression = lifted;
                                }
                            }
                            break;
                        }
                        child = parent;
                        parent = parent.ParentExpression;
                    }
                }
            }
            foreach (var o in exp.Operands())
            {
                if (!o.OperandRole.IsConstrainedClass)
                {
                    LoopLift(o.ChildExpression);
                }
            }
        }
    }

    private LetExpression Lift(Expression child, Expression newAction)
    {
        _changed = true;
        var childInfo = _expInfoMap[child];
        var actionInfo = _expInfoMap[newAction];
        var hoist = childInfo.LoopLevel - actionInfo.LoopLevel;
        var oldParent = child.ParentExpression!;
        var oldOperand = ExpressionTool.FindOperand(oldParent, child)!;
        var type = SequenceType.MakeSequenceType(child.ItemType, child.Cardinality);
        var let = new LetExpression
        {
            VariableQName = new StructuredQName("vv", NamespaceUri.SaxonGeneratedVariable,
                "v" + (_sequence++).ToString(CultureInfo.InvariantCulture)),
            RequiredType = type,
        };
        ExpressionTool.CopyLocationInfo(child, let);
        let.Sequence = child;
        let.NeedsLazyEvaluation = true;
        let.Action = newAction;
        let.AdoptChildExpression(newAction);
        var letInfo = new ExpInfo
        {
            Dependees = childInfo.Dependees,
            LoopLevel = actionInfo.LoopLevel,
        };
        if (childInfo.Dependees is not null && actionInfo.Dependees is not null)
        {
            letInfo.Dependees!.UnionWith(actionInfo.Dependees);
        }
        _expInfoMap[let] = letInfo;
        ExpressionTool.ProcessExpressionTree(child, null, (expression, _) =>
        {
            _expInfoMap[expression].LoopLevel -= hoist;
            return false;
        });
        var var = new LocalVariableReference(let);
        var properties = child.SpecialProperties & StaticProperty.NotUntypedAtomic;
        var.SetStaticType(type, null, properties);
        var.IsInLoop = true;
        let.AddReference(var, true);
        ExpressionTool.CopyLocationInfo(child, var);
        oldOperand.ChildExpression = var;
        if (_tracing)
        {
            var err = _config.Logger;
            err.LogInfo("OPT : At line " + child.Location.LineNumber.ToString(CultureInfo.InvariantCulture) + " of " + child.Location.SystemId);
            err.LogInfo("OPT : Lifted (" + child.ToShortString() + ") above (" + newAction.ToShortString() +
                          ") on line " + newAction.Location.LineNumber.ToString(CultureInfo.InvariantCulture));
            err.LogInfo("OPT : Expression after rewrite: " + let);
        }
        return let;
    }

    private sealed class ReferenceComparer : IEqualityComparer<Expression>
    {
        public static readonly ReferenceComparer Instance = new();

        public bool Equals(Expression? x, Expression? y) => ReferenceEquals(x, y);

        public int GetHashCode(Expression obj) => RuntimeHelpers.GetHashCode(obj);
    }
}
