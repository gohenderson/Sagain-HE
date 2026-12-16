// Ported from net/sf/saxon/expr/accum/Accumulator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Value;

namespace Sagain.Expr.Accum;

/// <summary>An XSLT 3.0 accumulator (<c>xsl:accumulator</c>): its initial value and its rules.</summary>
internal class Accumulator : Actor
{
    /// <summary>An accumulator with no rules yet.</summary>
    public Accumulator()
    {
        PreDescentRules = new SimpleMode(new StructuredQName("saxon", NamespaceUri.Saxon, "preDescent"));
        PostDescentRules = new SimpleMode(new StructuredQName("saxon", NamespaceUri.Saxon, "postDescent"));
        Body = Literal.MakeEmptySequence();
    }

    /// <inheritdoc/>
    public override SymbolicName SymbolicName => new(StandardNames.XslAccumulator, AccumulatorName!);

    /// <summary>Whether the accumulator is declared streamable.</summary>
    public bool IsDeclaredStreamable { get; set; }

    /// <summary>The accumulator's name.</summary>
    public StructuredQName? AccumulatorName { get; set; }

    /// <summary>The import precedence of its declaration.</summary>
    public int ImportPrecedence { get; set; }

    /// <summary>Whether the accumulator applies to every document, whatever the modes and sources say.</summary>
    public bool IsUniversallyApplicable { get; set; }

    /// <summary>Whether changes of value are logged (<c>saxon:trace</c>).</summary>
    public bool IsTracing { get; set; }

    /// <summary>The slots of the initial value expression's local variables.</summary>
    public SlotManager? SlotManagerForInitialValueExpression { get; set; }

    /// <summary>The rules with <c>phase="start"</c>, as a mode.</summary>
    public SimpleMode PreDescentRules { get; set; }

    /// <summary>The rules with <c>phase="end"</c>, as a mode.</summary>
    public SimpleMode PostDescentRules { get; set; }

    /// <summary>The initial value expression.</summary>
    public Expression? InitialValueExpression { get; set; }

    /// <summary>Adds an expression to the accumulator's body (which exists to find its component references).</summary>
    /// <param name="expression">The expression.</param>
    public void AddChildExpression(Expression expression) => Body = Block.MakeBlock(Body, expression);

    /// <summary>The declared type of the value.</summary>
    public SequenceType? Type { get; set; }

    /// <summary>Whether another accumulator has the same name.</summary>
    /// <param name="other">The other accumulator.</param>
    public bool IsCompatible(Accumulator other) =>
        AccumulatorName!.Equals((other ?? throw new ArgumentNullException(nameof(other))).AccumulatorName);

    /// <summary>The accumulator's name, as an object name.</summary>
    public StructuredQName? ObjectName => AccumulatorName;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => Export(output, null);

    /// <summary>Writes the accumulator to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <param name="componentIdMap">The component numbers, when exporting a package; otherwise null.</param>
    public void Export(ExpressionPresenter output, IDictionary<Component, int>? componentIdMap)
    {
        output.StartElement("accumulator");
        output.EmitAttribute("name", ObjectName!);
        output.EmitAttribute("line", LineNumber);
        output.EmitAttribute("module", SystemId);
        output.EmitAttribute("as", Type!.ToAlphaCode());
        output.EmitAttribute("streamable", IsDeclaredStreamable ? "1" : "0");
        output.EmitAttribute("slots", SlotManagerForInitialValueExpression!.NumberOfVariables);
        if (componentIdMap is not null)
        {
            output.EmitAttribute("binds", DeclaringComponent!.ListComponentReferences(componentIdMap));
        }
        if (IsUniversallyApplicable)
        {
            output.EmitAttribute("flags", "u");
        }
        output.SetChildRole("init");
        InitialValueExpression!.Export(output);
        void Action(Rule r)
        {
            var rule = (AccumulatorRule)r.Action;
            output.StartElement("accRule");
            output.EmitAttribute("slots", rule.StackFrameMap.NumberOfVariables);
            output.EmitAttribute("rank", r.Rank);
            if (rule.IsCapturing)
            {
                output.EmitAttribute("flags", "c");
            }
            r.Pattern.Export(output);
            r.Action.Export(output);
            output.EndElement();
        }
        output.StartElement("pre");
        output.EmitAttribute("slots", PreDescentRules.StackFrameSlotsNeeded);
        PreDescentRules.ProcessRules(Action);
        output.EndElement();
        output.StartElement("post");
        output.EmitAttribute("slots", PostDescentRules.StackFrameSlotsNeeded);
        PostDescentRules.ProcessRules(Action);
        output.EndElement();
        output.EndElement();
    }
}
