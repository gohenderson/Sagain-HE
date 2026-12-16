// Ported from net/sf/saxon/expr/flwor/WindowClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>A <c>window</c> clause of a FLWOR expression (sliding or tumbling).</summary>
internal class WindowClause : Clause
{
    /// <summary>The role of the window variable.</summary>
    public const int WindowVar = 0;

    /// <summary>The role of the start item variable.</summary>
    public const int StartItem = 1;

    /// <summary>The role of the start position variable.</summary>
    public const int StartItemPosition = 2;

    /// <summary>The role of the start's previous item variable.</summary>
    public const int StartPreviousItem = 3;

    /// <summary>The role of the start's next item variable.</summary>
    public const int StartNextItem = 4;

    /// <summary>The role of the end item variable.</summary>
    public const int EndItem = 5;

    /// <summary>The role of the end position variable.</summary>
    public const int EndItemPosition = 6;

    /// <summary>The role of the end's previous item variable.</summary>
    public const int EndPreviousItem = 7;

    /// <summary>The role of the end's next item variable.</summary>
    public const int EndNextItem = 8;

    private Operand? _sequenceOp;
    private Operand? _startConditionOp;
    private Operand? _endConditionOp;
    // An IntHashMap(10) in the Java: RangeVariables gives them in its order, which decides the
    // variables' slots.
    private Dictionary<int, LocalVariableBinding> _windowVars = [];

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.Window;

    /// <summary>Whether this is a sliding window (otherwise it's tumbling).</summary>
    public bool IsSlidingWindow { get; set; }

    /// <summary>Whether this is a tumbling window.</summary>
    public bool IsTumblingWindow => !IsSlidingWindow;

    /// <summary>Whether windows that the end condition never closes are kept (not <c>only end</c>).</summary>
    public bool IsIncludeUnclosedWindows { get; set; } = true;

    /// <summary>Checks the items of each window against the window variable's type, or null when no check is needed.</summary>
    public ItemTypeCheckingFunction? ItemTypeChecker { get; private set; }

    /// <summary>Whether the window variable's type allows only one item.</summary>
    public bool IsWindowMustBeSingleton { get; private set; }

    /// <summary>Sets the expression the windows are taken from, as an operand of the FLWOR expression.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="sequence">The expression.</param>
    public void InitSequence(FlworExpression flwor, Expression sequence) =>
        _sequenceOp = new Operand(flwor, sequence, OperandRole.Inspect);

    /// <summary>The expression the windows are taken from.</summary>
    public Expression Sequence
    {
        get => (_sequenceOp ?? throw new InvalidOperationException("The window clause has no sequence")).ChildExpression;
        set => (_sequenceOp ?? throw new InvalidOperationException("The window clause has no sequence")).ChildExpression = value;
    }

    /// <summary>Sets the start condition, as an operand of the FLWOR expression.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="startCondition">The condition.</param>
    public void InitStartCondition(FlworExpression flwor, Expression startCondition) =>
        _startConditionOp = new Operand(flwor, startCondition, OperandRole.Inspect);

    /// <summary>The start condition.</summary>
    public Expression StartCondition
    {
        get => (_startConditionOp ?? throw new InvalidOperationException("The window clause has no start condition")).ChildExpression;
        set => (_startConditionOp ?? throw new InvalidOperationException("The window clause has no start condition")).ChildExpression = value;
    }

    /// <summary>Sets the end condition, as an operand of the FLWOR expression.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="endCondition">The condition.</param>
    public void InitEndCondition(FlworExpression flwor, Expression endCondition) =>
        _endConditionOp = new Operand(flwor, endCondition, OperandRole.Inspect);

    /// <summary>The end condition, or null when there is none.</summary>
    public Expression? EndCondition
    {
        get => _endConditionOp?.ChildExpression;
        set => (_endConditionOp ?? throw new InvalidOperationException("The window clause has no end condition")).ChildExpression = value!;
    }

    /// <summary>Binds a variable of the clause, in one of the roles <see cref="WindowVar"/> to <see cref="EndNextItem"/>.</summary>
    /// <param name="role">The role.</param>
    /// <param name="binding">The variable.</param>
    /// <exception cref="XPathException">Another variable of the clause has the same name (XQST0103).</exception>
    public void SetVariableBinding(int role, LocalVariableBinding binding)
    {
        if (binding is null)
        {
            throw new ArgumentNullException(nameof(binding));
        }
        foreach (var b in _windowVars.Values)
        {
            if (b.VariableQName.Equals(binding.VariableQName))
            {
                throw new XPathException("Two variables in a window clause cannot have the same name (" +
                                         binding.VariableQName.DisplayName + ")", "XQST0103");
            }
        }
        _windowVars[role] = binding;
    }

    /// <summary>The variable in a role, or null when the clause doesn't bind one.</summary>
    /// <param name="role">The role.</param>
    public LocalVariableBinding? GetVariableBinding(int role) => _windowVars.TryGetValue(role, out var b) ? b : null;

    private LocalVariableBinding WindowVariable =>
        GetVariableBinding(WindowVar) ?? throw new InvalidOperationException("The window clause has no window variable");

    /// <inheritdoc/>
    public override void TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var requiredType = WindowVariable.RequiredType;
        var required = requiredType.PrimaryType;
        var supplied = Sequence.ItemType;
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        switch (th.Relationship(required, supplied))
        {
            case Affinity.SameType:
            case Affinity.Subsumes:
                break;
            case Affinity.Overlaps:
            case Affinity.SubsumedBy:
                ItemTypeChecker = new ItemTypeCheckingFunction(required,
                    () => new RoleDiagnostic(RoleDiagnostic.Variable, WindowVariable.VariableQName.DisplayName, 0),
                    Location, config);
                break;
            case Affinity.Disjoint:
                throw new XPathException("The items in the window will always be instances of "
                                         + supplied + ", never of the required type " + required, "XPTY0004", Location);
        }
        IsWindowMustBeSingleton = !Value.Cardinality.AllowsMany(requiredType.Cardinality);
        if (requiredType.Cardinality == StaticProperty.AllowsZero)
        {
            throw new XPathException("The value of the window variable can never be an empty sequence", "XPTY0004", Location);
        }
    }

    /// <summary>Checks a window's items against the window variable's type.</summary>
    /// <param name="w">The window.</param>
    /// <exception cref="XPathException">The window doesn't match.</exception>
    protected internal void CheckWindowContents(Window w)
    {
        if (w is null)
        {
            throw new ArgumentNullException(nameof(w));
        }
        if (IsWindowMustBeSingleton && w.Contents.Count > 1)
        {
            throw new XPathException("Required type of window allows only a single item; window has length " + w.Contents.Count,
                "XPTY0004", Location);
        }
        if (ItemTypeChecker is { } checker)
        {
            foreach (var item in w.Contents)
            {
                checker.MapItem(item);
            }
        }
        w.IsChecked = true;
    }

    /// <inheritdoc/>
    /// <remarks>As in the Java, the copy shares the original's variables.</remarks>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings)
    {
        var wc = new WindowClause
        {
            Location = Location,
            PackageData = PackageData,
            IsSlidingWindow = IsSlidingWindow,
            IsIncludeUnclosedWindows = IsIncludeUnclosedWindows,
        };
        wc.InitSequence(flwor, Sequence.Copy(rebindings));
        wc.InitStartCondition(flwor, StartCondition.Copy(rebindings));
        if (EndCondition is { } end)
        {
            wc.InitEndCondition(flwor, end.Copy(rebindings));
        }
        wc._windowVars = _windowVars;
        return wc;
    }

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context) => new WindowClausePull(source, this);

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context) =>
        new WindowClausePush(output, destination, this);

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        processor(_sequenceOp!);
        processor(_startConditionOp!);
        if (_endConditionOp is not null)
        {
            processor(_endConditionOp);
        }
    }

    /// <inheritdoc/>
    public override LocalVariableBinding[] RangeVariables
    {
        get
        {
            var vars = new LocalVariableBinding[_windowVars.Count];
            var i = 0;
            foreach (var binding in Z.IntHashMapOrder.Order(_windowVars, 10))
            {
                vars[i++] = binding.Value;
            }
            return vars;
        }
    }

    /// <summary>Sets the start variables for an item and tests the start condition.</summary>
    /// <param name="previous">The item before, or null.</param>
    /// <param name="current">The item.</param>
    /// <param name="next">The item after, or null.</param>
    /// <param name="position">The item's position.</param>
    /// <param name="context">The dynamic context.</param>
    protected internal bool MatchesStart(IItem? previous, IItem? current, IItem? next, int position, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        SetVariable(StartItem, current!, context);
        SetVariable(StartItemPosition, new Int64Value(position), context);
        SetVariable(StartNextItem, MakeValue(next), context);
        SetVariable(StartPreviousItem, MakeValue(previous), context);
        return StartCondition.EffectiveBooleanValue(context);
    }

    /// <summary>Sets the start and end variables for an item and tests the end condition.</summary>
    /// <param name="window">The open window.</param>
    /// <param name="previous">The item before, or null.</param>
    /// <param name="current">The item.</param>
    /// <param name="next">The item after, or null.</param>
    /// <param name="position">The item's position.</param>
    /// <param name="context">The dynamic context.</param>
    protected internal bool MatchesEnd(Window window, IItem? previous, IItem? current, IItem? next, int position, IXPathContext context)
    {
        if (window is null)
        {
            throw new ArgumentNullException(nameof(window));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        SetVariable(StartItem, window.StartItem!, context);
        SetVariable(StartItemPosition, new Int64Value(window.StartPosition), context);
        SetVariable(StartNextItem, MakeValue(window.StartNextItem), context);
        SetVariable(StartPreviousItem, MakeValue(window.StartPreviousItem), context);
        SetVariable(EndItem, current!, context);
        SetVariable(EndItemPosition, Int64Value.MakeIntegerValue(position), context);
        SetVariable(EndNextItem, MakeValue(next), context);
        SetVariable(EndPreviousItem, MakeValue(previous), context);
        return EndCondition!.EffectiveBooleanValue(context);
    }

    /// <summary>Puts a value in the slot of the variable in a role, if the clause binds one.</summary>
    /// <param name="role">The role.</param>
    /// <param name="value">The value.</param>
    /// <param name="context">The dynamic context.</param>
    internal void SetVariable(int role, ISequence value, IXPathContext context)
    {
        if (GetVariableBinding(role) is { } binding)
        {
            context.SetLocalVariable(binding.LocalSlotNumber, value);
        }
    }

    /// <summary>The item, or the empty sequence for null.</summary>
    /// <param name="item">The item, or null.</param>
    protected internal static ISequence MakeValue(IItem? item) => item is null ? EmptySequence.Instance : item;

    /// <summary>A window: where it starts and ends, and its items.</summary>
    protected internal sealed class Window
    {
        /// <summary>The first item.</summary>
        public IItem? StartItem { get; set; }

        /// <summary>The first item's position.</summary>
        public int StartPosition { get; set; }

        /// <summary>The item before the first, or null.</summary>
        public IItem? StartPreviousItem { get; set; }

        /// <summary>The item after the first, or null.</summary>
        public IItem? StartNextItem { get; set; }

        /// <summary>The last item.</summary>
        public IItem? EndItem { get; set; }

        /// <summary>The last item's position, or 0 while the window is open.</summary>
        public int EndPosition { get; set; }

        /// <summary>The item before the last, or null.</summary>
        public IItem? EndPreviousItem { get; set; }

        /// <summary>The item after the last, or null.</summary>
        public IItem? EndNextItem { get; set; }

        /// <summary>The items.</summary>
        public List<IItem> Contents { get; } = [];

        /// <summary>Whether the window has been given to the next clause.</summary>
        public bool IsDespatched { get; set; }

        /// <summary>
        /// Whether the window's items have been checked against the window variable's type
        /// (new in the port: SAXON-BUGS.md, 68).
        /// </summary>
        public bool IsChecked { get; set; }

        /// <summary>Whether the window has ended.</summary>
        public bool IsFinished => EndPosition > 0;
    }

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement(IsSlidingWindow ? "slidingWindow" : "tumblingWindow");
        output.StartSubsidiaryElement("select");
        Sequence.Export(output);
        output.EndSubsidiaryElement();
        output.StartSubsidiaryElement("start");
        StartCondition.Export(output);
        output.EndSubsidiaryElement();
        if (EndCondition is not null)
        {
            output.StartSubsidiaryElement("end");
            EndCondition.Export(output);
            output.EndSubsidiaryElement();
        }
        output.EndElement();
    }
}
