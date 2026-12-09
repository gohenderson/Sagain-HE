// Ported from net/sf/saxon/expr/accum/Accumulator.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Expr.Instruct;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Expr.Accum;

/// <summary>An XSLT 3.0 accumulator (<c>xsl:accumulator</c>): its initial value and its rules.</summary>
/// <remarks>Exporting a compiled accumulator (SEF files) comes with packages.</remarks>
public class Accumulator : Actor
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
}
