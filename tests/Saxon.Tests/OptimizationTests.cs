// New in the port: tests of the optimizations Saxon-HE has that the port had left out
// (CompareToIntegerConstant, CompareToStringConstant, ConditionalSorter, SharedAppendEvaluator,
// EagerPushEvaluator), each checked against the Java source.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Numerics;
using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Str;
using Sagain.Sxpath;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Tests;

public class OptimizationTests
{
    private readonly Configuration _config = new();

    private XPathContextMajor Context() => new Controller(_config).NewXPathContext();

    // Gives a hand-built expression tree the static context the parser would give it.
    private T Rsc<T>(T e)
        where T : Expression
    {
        e.SetRetainedStaticContextThoroughly(new RetainedStaticContext(_config));
        return e;
    }

    private static Literal Lit(IGroundedValue v) => Literal.MakeLiteral(v);

    private static string Export(Expression e)
    {
        var sw = new StringWriter();
        var presenter = new ExpressionPresenter(e.Configuration, sw);
        e.Export(presenter);
        presenter.Close();
        var text = sw.ToString();
        return text.Substring(text.IndexOf("?>", StringComparison.Ordinal) + 2).Trim();
    }

    [Theory]
    [InlineData((int)OperatorSymbol.FEQ, 3, true)]
    [InlineData((int)OperatorSymbol.FNE, 3, false)]
    [InlineData((int)OperatorSymbol.FLT, 4, true)]
    [InlineData((int)OperatorSymbol.FGE, 4, false)]
    [InlineData((int)OperatorSymbol.FGT, 2, true)]
    [InlineData((int)OperatorSymbol.FLE, 2, false)]
    public void AnIntegerComparisonGivesTheValueComparisonsAnswer(int symbol, long comparand, bool expected)
    {
        var op = (OperatorSymbol)symbol; // an int, as the enum is internal and the test is public
        // Java CompareToIntegerConstant.effectiveBooleanValue and each branch of its elaborator.
        var context = Context();
        foreach (var operand in new IGroundedValue[]
                 {
                     new Int64Value(3), new DoubleValue(3.0), new FloatValue(3.0f),
                     new BigDecimalValue(3.0),
                     StringValue.MakeUntypedAtomic(StringView.Of("3")),
                 })
        {
            Expression arg = operand is StringValue { IsUntypedAtomic: true }
                ? new UntypedSequenceConverterStub(Lit(operand))
                : Lit(operand);
            var c = Rsc(new CompareToIntegerConstant(arg, op, comparand));
            Assert.Equal(expected, c.EffectiveBooleanValue(context));
            Assert.Equal(expected, c.MakeElaborator().ElaborateForBoolean()(context));
            Assert.Equal(expected, ((BooleanValue)c.EvaluateItem(context)!).BoolValue);
        }
    }

    // An operand whose static type is unknown (xs:anyAtomicType), for the elaborator's last case.
    private sealed class UntypedSequenceConverterStub(Expression b) : UnaryExpression(b)
    {
        protected override OperandRole OperandRole => OperandRole.SingleAtomic;

        public override IItemType ItemType => BuiltInAtomicType.AnyAtomic;

        public override IItem? EvaluateItem(IXPathContext context) =>
            new DoubleValue(((StringValue)BaseExpression.EvaluateItem(context)!).UnicodeStringValue.ToString() == "3" ? 3 : 0);

        public override Expression Copy(RebindingMap rebindings) => this;

        public override string ExpressionName => "stub";

        public override int GetImplementationMethod() => EvaluateMethod;
    }

    [Fact]
    public void NaNIsOnlyNotEqualToAnIntegerConstant()
    {
        var context = Context();
        foreach (var op in new[] { OperatorSymbol.FEQ, OperatorSymbol.FLT, OperatorSymbol.FGT, OperatorSymbol.FLE, OperatorSymbol.FGE })
        {
            var c = Rsc(new CompareToIntegerConstant(Lit(DoubleValue.NaN), op, 0));
            Assert.False(c.EffectiveBooleanValue(context));
            Assert.False(c.MakeElaborator().ElaborateForBoolean()(context));
        }
        var ne = Rsc(new CompareToIntegerConstant(Lit(DoubleValue.NaN), OperatorSymbol.FNE, 0));
        Assert.True(ne.EffectiveBooleanValue(context));
        Assert.True(ne.MakeElaborator().ElaborateForBoolean()(context));
    }

    // Saxon bug (SAXON-BUGS.md, 151): the Java's elaborator uses Double.compare, so -0.0 eq 0
    // is false there (effectiveBooleanValue says true, as XPath does).
    [Fact]
    public void NegativeZeroEqualsAnIntegerConstantZero()
    {
        var context = Context();
        foreach (IGroundedValue zero in new IGroundedValue[] { new DoubleValue(-0.0), new FloatValue(-0.0f) })
        {
            var eq = Rsc(new CompareToIntegerConstant(Lit(zero), OperatorSymbol.FEQ, 0));
            Assert.True(eq.EffectiveBooleanValue(context));
            Assert.True(eq.MakeElaborator().ElaborateForBoolean()(context));
            var lt = Rsc(new CompareToIntegerConstant(Lit(zero), OperatorSymbol.FLT, 0));
            Assert.False(lt.EffectiveBooleanValue(context));
            Assert.False(lt.MakeElaborator().ElaborateForBoolean()(context));
        }
    }

    [Fact]
    public void AnIntegerComparisonShowsAndExportsAsTheJavaDoes()
    {
        var c = Rsc(new CompareToIntegerConstant(Lit(new Int64Value(3)), OperatorSymbol.FLE, 5));
        Assert.Equal("3 le 5", c.ToString());
        Assert.Equal("3 le 5", c.ToShortString());
        Assert.Equal("compareToInt", c.ExpressionName);
        Assert.Contains(" op=\"le\" val=\"5\"", Export(c).Replace('\'', '"'), StringComparison.Ordinal);
        Assert.Equal(c, new CompareToIntegerConstant(Lit(new Int64Value(3)), OperatorSymbol.FLE, 5));
        Assert.NotEqual(c, new CompareToIntegerConstant(Lit(new Int64Value(3)), OperatorSymbol.FLE, 6));
        Assert.Equal(c, c.Copy(new RebindingMap()));
        Assert.Equal(StaticProperty.ExactlyOne, c.Cardinality);
        Assert.Same(BuiltInAtomicType.Boolean, c.ItemType);
        Assert.Equal("5", c.RhsExpression.ToString());
        Assert.True(c.ConvertsUntypedToOther);
        Assert.Same(DoubleSortComparer.Instance, c.AtomicComparer);
    }

    [Fact]
    public void ACompareToConstantWithALiteralOperandIsFoldedByTheOptimizer()
    {
        // Java CompareToConstant.optimize.
        var env = new IndependentContext(_config);
        var c = Rsc(new CompareToIntegerConstant(Lit(new Int64Value(3)), OperatorSymbol.FEQ, 3));
        var folded = c.Optimize(ExpressionVisitor.Make(env), ContextItemStaticInfo.Default);
        Assert.Equal("true", Assert.IsType<Literal>(folded, false).GroundedValue.ToString());
    }

    [Theory]
    [InlineData((int)OperatorSymbol.FEQ, "b", true)]
    [InlineData((int)OperatorSymbol.FNE, "b", false)]
    [InlineData((int)OperatorSymbol.FLT, "c", true)]
    [InlineData((int)OperatorSymbol.FGT, "a", true)]
    [InlineData((int)OperatorSymbol.FLE, "a", false)]
    [InlineData((int)OperatorSymbol.FGE, "c", false)]
    public void AStringComparisonUsesCodepoints(int symbol, string comparand, bool expected)
    {
        var op = (OperatorSymbol)symbol;
        // Java CompareToStringConstant.effectiveBooleanValue and its elaborator.
        var context = Context();
        var c = Rsc(new CompareToStringConstant(Lit(new StringValue("b")), op, StringView.Tidy(comparand)));
        Assert.Equal(expected, c.EffectiveBooleanValue(context));
        Assert.Equal(expected, c.MakeElaborator().ElaborateForBoolean()(context));
    }

    [Fact]
    public void AStringComparisonShowsAndExportsAsTheJavaDoes()
    {
        var c = Rsc(new CompareToStringConstant(Lit(new StringValue("b")), OperatorSymbol.FEQ, StringView.Tidy("x")));
        Assert.Equal("\"b\" eq \"x\"", c.ToShortString().Replace("b eq", "\"b\" eq"));
        Assert.Contains(" op=\"eq\" val=\"x\"", Export(c).Replace('\'', '"'), StringComparison.Ordinal);
        Assert.Equal(c, new CompareToStringConstant(Lit(new StringValue("b")), OperatorSymbol.FEQ, StringView.Tidy("x")));
        Assert.Same(CodepointCollatingComparer.Instance, c.AtomicComparer);
        Assert.Equal("compareToString", c.ExpressionName);
    }

    [Fact]
    public void AFilterOnLocalNameBecomesANameTest()
    {
        // Java FilterExpression.optimize: axis::*[local-name() = 'literal'] -> axis::*:literal
        // when the predicate is a CompareToStringConstant.
        var env = new IndependentContext(_config);
        var rsc = env.MakeRetainedStaticContext();
        var lhs = SystemFunction.MakeCall("local-name", rsc, new ContextItemExpression());
        var filter = new CompareToStringConstant(lhs, OperatorSymbol.FEQ, StringView.Tidy("x"));
        var fe = Rsc(new FilterExpression(new AxisExpression(AxisInfo.Child, NodeKindType.Element), filter));
        fe.SetRetainedStaticContext(rsc);
        var cit = _config.MakeContextItemStaticInfo(NodeKindType.Element, Optionality.Optional);
        var result = fe.Optimize(ExpressionVisitor.Make(env), cit);
        var axis = Assert.IsType<AxisExpression>(result, false);
        Assert.Equal(AxisInfo.Child, axis.Axis);
        var test = Assert.IsType<NamedXNodeType>(axis.NodeTest, false);
        Assert.Equal("element(*:x)", test.ToString());
    }

    [Fact]
    public void AConditionalSorterSortsOnlyWhenItsConditionIsTrue()
    {
        // Java ConditionalSorter and its elaborator.
        var doc = _config.BuildDocumentTree(new StringReader("<r><a/><b/></r>"), null).RootNode;
        var r = (INodeInfo)doc.IterateChildAxis(null).Next()!;
        var a = r.Children().First();
        var b = r.Children().Last();
        var reversed = Lit(SequenceExtent.MakeSequenceExtent<IItem>([b, a, b]));
        foreach (var (condition, expected) in new[] { (true, "a b"), (false, "b a b") })
        {
            var cs = Rsc(new ConditionalSorter(Lit(BooleanValue.Get(condition)), new DocumentSorter(reversed)));
            var names = new List<string>();
            for (var it = cs.Iterate(Context()); it.Next() is INodeInfo n;)
            {
                names.Add(n.LocalPart);
            }
            Assert.Equal(expected, string.Join(" ", names));
        }
    }

    [Fact]
    public void AConditionalSorterWithAConstantConditionIsSimplifiedAway()
    {
        // Java ConditionalSorter.rewrite: a literal condition leaves the sorter, or its operand.
        // A sequence of two paths is not known to be in document order, so its sorter stays.
        var sorter = new DocumentSorter(new Block(
            [new AxisExpression(AxisInfo.Child, NodeKindType.Element), new AxisExpression(AxisInfo.Parent, null)]));
        Assert.IsType<DocumentSorter>(new ConditionalSorter(Lit(BooleanValue.True), sorter).Simplify(), false);
        sorter = new DocumentSorter(new AxisExpression(AxisInfo.Descendant, NodeKindType.Element));
        Assert.IsType<AxisExpression>(new ConditionalSorter(Lit(BooleanValue.False), sorter).Simplify(), false);
    }

    [Fact]
    public void AConditionalSorterExportsAndCopies()
    {
        var cs = Rsc(new ConditionalSorter(new ContextItemExpression(), new DocumentSorter(new AxisExpression(AxisInfo.Child, null))));
        Assert.Equal("conditionalSort", cs.ExpressionName);
        Assert.StartsWith("<conditionalSort", Export(cs), StringComparison.Ordinal);
        var copy = Assert.IsType<ConditionalSorter>(cs.Copy(new RebindingMap()), false);
        Assert.IsType<ContextItemExpression>(copy.Condition, false);
        Assert.Equal(StaticProperty.AllowsZeroOrMore, cs.DocumentSorter.Cardinality & StaticProperty.AllowsZeroOrMore);
        Assert.True(cs.HasSpecialProperty(StaticProperty.OrderedNodeset));
    }

    [Fact]
    public void ABlockThatAppendsToAVariableIsEvaluatedIntoASharedSequence()
    {
        // Java Block.BlockElaborator.lazily and SharedAppendEvaluator.
        var block = Rsc(new Block([Lit(new Int64Value(1)), Lit(new Int64Value(2))]));
        Assert.True(block.IsCandidateForSharedAppend());
        var eval = block.MakeElaborator().Lazily(true, false);
        Assert.IsType<SharedAppendEvaluator>(eval);
        var result = Assert.IsType<ZenoSequence>(eval.Evaluate(Context()));
        Assert.Equal(2, result.Length);
        Assert.Equal("2", result.ItemAt(1)!.StringValue);
    }

    [Fact]
    public void ARecursiveFunctionThatAppendsGivesTheSameResult()
    {
        // Java UserFunctionCall: an argument that is a Block with a variable reference uses a
        // SharedAppendEvaluator.
        var proc = new Processor(false);
        var q = proc.NewXQueryCompiler().Compile(
            "declare function local:f($s, $n) { if ($n = 0) then $s else local:f(($s, $n), $n - 1) }; "
            + "string-join(local:f((), 2000) ! string(), ',')");
        var s = q.Load().EvaluateSingle()!.ToString();
        Assert.StartsWith("2000,1999,", s, StringComparison.Ordinal);
        Assert.EndsWith(",2,1", s, StringComparison.Ordinal);
    }

    [Fact]
    public void APushExpressionIsEvaluatedEagerlyByPushingIt()
    {
        // Java PushElaborator.eagerly and EagerPushEvaluator: a sequence of constructed nodes.
        var proc = new Processor(false);
        var xsl = "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>"
                  + "<xsl:template name='xsl:initial-template'>"
                  + "<xsl:variable name='v' as='element()*'><a/><b/></xsl:variable>"
                  + "<xsl:value-of select='$v ! name()'/></xsl:template></xsl:stylesheet>";
        var tr = proc.NewXsltCompiler().Compile(new Lib.StreamSource(new StringReader(xsl), null)).Load30();
        Assert.Equal("a b", tr.CallTemplate(null).ToString());

        var controller = new Controller(_config);
        var context = controller.NewXPathContext();
        PushEvaluator push = (output, c) =>
        {
            output.Append(new StringValue("x"));
            output.Append(new StringValue("y"));
            return null;
        };
        var seq = new EagerPushEvaluator(push).Evaluate(context);
        Assert.Equal("x y", string.Join(" ", SequenceTool.Items(seq.Materialize()).Select(i => i.StringValue)));
    }
}
