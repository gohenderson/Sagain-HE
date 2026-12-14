// Ported from net/sf/saxon/expr/accum/AccumulatorData.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Runtime.CompilerServices;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Trans.Rules;
using Saxon.Tree.Iter;
using Saxon.Tree.Util;

namespace Saxon.Expr.Accum;

/// <summary>
/// The values of an accumulator for the nodes of one document, computed in one pass over it:
/// a list of the values at each change, in document order, searched by position.
/// </summary>
/// <remarks>
/// Tracing with trace listeners isn't ported. The Java catches a <c>StackOverflowError</c>,
/// which .NET can't; the port checks the stack (as for function calls) and raises the same
/// error, XTDE3400.
/// </remarks>
/// <param name="acc">The accumulator.</param>
internal class AccumulatorData(Accumulator? acc) : IAccumulatorData
{
    private readonly List<(Visit Visit, ISequence Value)> _values = [];
    private bool _building;

    /// <inheritdoc/>
    public Accumulator? Accumulator { get; } = acc;

    /// <summary>Computes the accumulator's values for every node of a document.</summary>
    /// <param name="doc">The document's root node.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A rule failed, or the accumulator uses its own value (XTDE3400).</exception>
    public void BuildIndex(INodeInfo doc, IXPathContext context)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var accumulator = Accumulator!;
        if (_building)
        {
            throw new XPathException("Accumulator " + accumulator.AccumulatorName!.DisplayName +
                                     " requires access to its own value", "XTDE3400");
        }
        _building = true;
        var initialValue = accumulator.InitialValueExpression!;
        var c2 = context.NewContext();
        c2.OpenStackFrame(accumulator.SlotManagerForInitialValueExpression!);
        c2.CurrentIterator = new ManualIterator(doc);
        ISequence val = SequenceTool.ToGroundedValue(initialValue.Iterate(c2));
        _values.Add((new Visit(doc, false), val));
        Lib.ITraceListener? listener = null;
        if (context.Controller!.IsTracing)
        {
            listener = context.Controller.TraceListener;
        }
        val = VisitNode(doc, val, c2, listener);
        _values.Add((new Visit(doc, true), val));
        _values.TrimExcess();
        _building = false;
    }

    /// <summary>Applies the accumulator's rules to a node and its descendants (Java <c>visit</c>).</summary>
    private ISequence VisitNode(INodeInfo node, ISequence value, IXPathContext context, Lib.ITraceListener? listener)
    {
        try
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
        }
        catch (InsufficientExecutionStackException)
        {
            throw new XPathException.StackOverflow(
                    "Too many nested accumulator evaluations. The accumulator definition may have cyclic dependencies",
                    "XTDE3400", Accumulator)
                .WithXPathContext(context);
        }
        var accumulator = Accumulator!;
        listener?.StartCurrentItem(node);
        ((ManualIterator)context.CurrentIterator!).SetContextItem(node);
        var rule = accumulator.PreDescentRules.GetRule(node, context);
        if (rule is not null)
        {
            value = ProcessRule(rule, node, false, value, context);
            LogChange(node, value, context, " BEFORE ");
        }
        var children = node.IterateChildAxis(null);
        for (var kid = (INodeInfo?)children.Next(); kid is not null; kid = (INodeInfo?)children.Next())
        {
            value = VisitNode(kid, value, context, listener);
        }
        ((ManualIterator)context.CurrentIterator!).SetContextItem(node);
        rule = accumulator.PostDescentRules.GetRule(node, context);
        if (rule is not null)
        {
            value = ProcessRule(rule, node, true, value, context);
            LogChange(node, value, context, " AFTER ");
        }
        listener?.EndCurrentItem(node);
        return value;
    }

    private void LogChange(INodeInfo node, ISequence value, IXPathContext context, string phase)
    {
        if (Accumulator!.IsTracing)
        {
            context.Configuration.Logger.LogInfo(
                Accumulator.AccumulatorName!.DisplayName + phase + Navigator.GetPath(node) + ": " + Err.DepictSequence(value));
        }
    }

    private ISequence ProcessRule(Rule rule, INodeInfo node, bool isPostDescent, ISequence value, IXPathContext context)
    {
        var target = (AccumulatorRule)rule.Action;
        var delta = target.NewValueExpression;
        var c2 = context.NewCleanContext();
        c2.CurrentIterator = new ManualIterator(node);
        c2.OpenStackFrame(target.StackFrameMap);
        c2.SetLocalVariable(0, value);
        c2.SetCurrentComponent(Accumulator!.DeclaringComponent);
        c2.TemporaryOutputState = StandardNames.XslAccumulatorRule;
        value = ExpressionTool.EagerEvaluate(delta, c2);
        if (node.Parent is null && !isPostDescent && _values.Count == 1)
        {
            // Overwrite the value for the document node if there's a rule for it
            _values.Clear();
        }
        _values.Add((new Visit(node, isPostDescent), value));
        return value;
    }

    /// <inheritdoc/>
    public ISequence GetValue(INodeInfo node, bool postDescent) =>
        Search(0, _values.Count, new Visit(node, postDescent));

    private ISequence Search(int start, int end, Visit sought)
    {
        if (start == end)
        {
            var rel = sought.CompareTo(_values[start].Visit);
            return rel < 0 ? _values[start - 1].Value : _values[start].Value;
        }
        var mid = (start + end) / 2;
        return sought.CompareTo(_values[mid].Visit) <= 0 ? Search(start, mid, sought) : Search(mid + 1, end, sought);
    }

    // A visit to a node: before (false) or after (true) its descendants.
    private readonly struct Visit(INodeInfo node, bool isPostDescent)
    {
        public INodeInfo Node { get; } = node;

        public bool IsPostDescent { get; } = isPostDescent;

        public int CompareTo(Visit other) => Navigator.ComparePosition(Node, other.Node) switch
        {
            AxisInfo.Self => IsPostDescent == other.IsPostDescent ? 0 : IsPostDescent ? +1 : -1,
            AxisInfo.Preceding => -1,
            AxisInfo.Following => +1,
            AxisInfo.Ancestor => IsPostDescent ? +1 : -1,
            AxisInfo.Descendant => other.IsPostDescent ? -1 : +1,
            _ => throw new InvalidOperationException(),
        };
    }
}
