// New in the port: tests of push-mode evaluation of for expressions and FLWOR expressions
// (ForExpression, OuterForExpression and FLWORExpression's elaborateForPush, and the
// TuplePush streams of the clauses). Each expected result is what the Java reference gives
// for the query run to a serializer (XQueryEvaluator.run), which evaluates the query in push
// mode; pulling the same query must give the same result.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Api;
using Saxon.Lib;

namespace Saxon.Tests.Query;

public class PushEvaluationTests
{
    private readonly Processor _proc = new(false);

    private string Push(string query)
    {
        var writer = new StringWriter();
        var serializer = _proc.NewSerializer(writer);
        serializer.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        _proc.NewXQueryCompiler().Compile(query).Load().Run(serializer);
        return writer.ToString();
    }

    private string Pull(string query)
    {
        var writer = new StringWriter();
        var serializer = _proc.NewSerializer(writer);
        serializer.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        serializer.SerializeXdmValue(_proc.NewXQueryCompiler().Compile(query).Load().Evaluate());
        return writer.ToString();
    }

    [Theory]
    [InlineData("for $i in 1 to 3 return <e n=\"{$i}\">{$i * 2}</e>",
        "<e n=\"1\">2</e><e n=\"2\">4</e><e n=\"3\">6</e>")]
    [InlineData("for $i at $p in ('a', 'b', 'c') return <e p=\"{$p}\">{$i}</e>",
        "<e p=\"1\">a</e><e p=\"2\">b</e><e p=\"3\">c</e>")]
    [InlineData("for $x allowing empty at $p in () return <e p=\"{$p}\" empty=\"{empty($x)}\"/>",
        "<e p=\"0\" empty=\"true\"/>")]
    [InlineData("for $x allowing empty at $p in (5, 6) return <e p=\"{$p}\">{$x}</e>",
        "<e p=\"1\">5</e><e p=\"2\">6</e>")]
    [InlineData("for $x in 1 to 10 let $y := $x * $x where $y mod 2 = 0 return <sq>{$y}</sq>",
        "<sq>4</sq><sq>16</sq><sq>36</sq><sq>64</sq><sq>100</sq>")]
    [InlineData("for $x in (3, 1, 2) order by $x descending return <o>{$x}</o>",
        "<o>3</o><o>2</o><o>1</o>")]
    [InlineData("for $x in ('b', 'a', 'c', 'a') order by $x, string-length($x) count $c return <o c=\"{$c}\">{$x}</o>",
        "<o c=\"1\">a</o><o c=\"2\">a</o><o c=\"3\">b</o><o c=\"4\">c</o>")]
    [InlineData("for $x in 1 to 9 group by $k := $x mod 3 order by $k return <g k=\"{$k}\">{sum($x)}</g>",
        "<g k=\"0\">18</g><g k=\"1\">12</g><g k=\"2\">15</g>")]
    [InlineData("for tumbling window $w in 1 to 10 start $s when $s mod 3 = 1 return <w>{$w}</w>",
        "<w>1 2 3</w><w>4 5 6</w><w>7 8 9</w><w>10</w>")]
    [InlineData("for sliding window $w in 1 to 6 start at $sp when true() end at $ep when $ep - $sp = 2 return <w s=\"{$sp}\">{$w}</w>",
        "<w s=\"1\">1 2 3</w><w s=\"2\">2 3 4</w><w s=\"3\">3 4 5</w><w s=\"4\">4 5 6</w><w s=\"5\">5 6</w><w s=\"6\">6</w>")]
    [InlineData("for tumbling window $w in (2, 4, 6, 8, 10) start $s previous $sprev next $snext when true() end $e when $e - $s = 2 return <w>{$sprev, '|', $w, '|', $snext}</w>",
        "<w>| 2 4 | 4</w><w>4 | 6 8 | 8</w><w>8 | 10 |</w>")]
    [InlineData("for sliding window $w in 1 to 5 start when true() only end $e when $e mod 2 = 0 return <w>{$w}</w>",
        "<w>1 2</w><w>2</w><w>3 4</w><w>4</w>")]
    [InlineData("<r>{for $a in (1, 2) for $b in ('x', 'y') return <p>{$a, $b}</p>}</r>",
        "<r><p>1 x</p><p>1 y</p><p>2 x</p><p>2 y</p></r>")]
    [InlineData("for $x in 1 to 3 return (<a/>, 'text', $x)",
        "<a/>text 1<a/>text 2<a/>text 3")]
    public void AForOrFlworExpressionGivesTheSameResultPushedOrPulled(string query, string expected)
    {
        Assert.Equal(expected, Push(query));
        Assert.Equal(expected, Pull(query));
    }

    [Fact]
    public void AnOrderByOfValuesThatCantBeComparedFailsPushed()
    {
        // OrderByClausePush.close: the Java reference gives XPTY0004 for this query, run or pulled.
        var e = Assert.Throws<SaxonApiException>(() => Push("for $x in (1, 'a', 2) order by $x return $x"));
        Assert.Equal("XPTY0004", e.ErrorCode?.LocalName);
    }

    [Fact]
    public void AFlworTraceClauseLabelsItsLinesByTheDirectionOfEvaluation()
    {
        // DiagnosticClausePush.processTuple labels each line "FLWOR->", DiagnosticClausePull
        // "FLWOR<-". The Java reference's Query command (which runs the query in push mode)
        // writes these lines for this query.
        var logger = new ListLogger();
        var ev = _proc.NewXQueryCompiler().Compile("for $x in 1 to 2 trace ($x, 'a') return <e>{$x}</e>").Load();
        ev.TraceFunctionLogger = logger;
        var writer = new StringWriter();
        ev.Run(_proc.NewSerializer(writer));
        Assert.Equal(
            ["FLWOR-> 1/1: xs:integer: 1", "FLWOR-> 1/2: xs:string: a", "FLWOR-> 2/1: xs:integer: 2",
             "FLWOR-> 2/2: xs:string: a"],
            logger.Lines);
    }

    private sealed class ListLogger : Logger
    {
        public List<string> Lines { get; } = [];

        public override void Println(string message, int severity) => Lines.Add(message);
    }
}
