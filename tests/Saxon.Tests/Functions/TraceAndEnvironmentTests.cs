// New in the port: tests of fn:trace's output and of the environment variable functions, which
// the reference answers (XPathReferenceTests) can't show: they compare results, not what is
// logged, and the Java reference reads its own process's environment. The expected trace lines
// were checked against the Java with net.sf.saxon.Query.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Sxpath;

namespace Sagain.Tests.Functions;

public class TraceAndEnvironmentTests
{
    private sealed class ListLogger : Logger
    {
        public List<string> Lines { get; } = [];

        public override void Println(string message, int severity) => Lines.Add(message);
    }

    private sealed class Variables(Dictionary<string, string> vars) : IEnvironmentVariableResolver
    {
        public ISet<string> GetAvailableEnvironmentVariables() => new HashSet<string>(vars.Keys);

        public string? GetEnvironmentVariable(string name) => vars.TryGetValue(name, out var v) ? v : null;
    }

    private static List<string> Run(Configuration config, string xpath, INodeInfo? doc = null)
    {
        var xpe = new XPathEvaluator(config).CreateExpression(xpath);
        return xpe.Evaluate(xpe.CreateDynamicContext(doc)).Select(i => i.StringValue).ToList();
    }

    [Fact]
    public void TraceWritesEachItemWithItsTypeAndPosition()
    {
        var logger = new ListLogger();
        var config = new Configuration { Logger = logger };
        var doc = (INodeInfo)config.BuildDocumentTree(new StringReader("<doc><a/><a x=\"1\"/></doc>"), null).RootNode;
        var result = Run(config,
            "count(trace((/doc/a[2], /doc/a[2]/@x, 1.5, xs:untypedAtomic('u'), map{'k':(1,2)}, [], ['x', 'y'], abs#1, true()), 'L'))," +
            " trace((), 'E'), trace(5), count(trace((map{1:2}, [3]), 'M'))", doc);
        Assert.Equal(["9", "5", "2"], result);
        Assert.Equal(
        [
            "L [1]: element(a, xs:untyped): /doc/a[2]",
            "L [2]: attribute(x, xs:untypedAtomic): /doc/a[2]/@x",
            "L [3]: xs:decimal: 1.5",
            "L [4]: xs:untypedAtomic: u",
            "L [5]: {\"k\": (1, 2) }",
            "L [6]: []",
            "L [7]: [\"x\", \"y\"]",
            "L [8]: function fn:abs#1",
            "L [9]: xs:boolean: true",
            "E: empty sequence",
            "* [1]: xs:integer: 5",
            "M [1]: {1:2}",
            "M [2]: [3, ]",
        ], logger.Lines);
    }

    [Fact]
    public void TraceWritesNothingWithoutADestination()
    {
        var config = new Configuration();
        var xpe = new XPathEvaluator(config).CreateExpression("trace(1 to 3, 'x')");
        var context = xpe.CreateDynamicContext(null);
        context.XPathContextObject.Controller!.TraceFunctionDestination = null;
        Assert.Equal(["1", "2", "3"], xpe.Evaluate(context).Select(i => i.StringValue));
    }

    [Fact]
    public void EnvironmentVariablesComeFromTheResolver()
    {
        var config = new Configuration
        {
            EnvironmentVariableResolver = new Variables(new() { ["A"] = "1", ["EMPTY"] = "" }),
        };
        Assert.Equal(["1", "", "true", "A EMPTY"],
            Run(config, "environment-variable('A'), environment-variable('EMPTY'), empty(environment-variable('B')), string-join(sort(available-environment-variables()), ' ')"));
    }

    [Fact]
    public void NoEnvironmentVariablesWithoutExternalFunctions()
    {
        var config = new Configuration
        {
            EnvironmentVariableResolver = new Variables(new() { ["A"] = "1" }),
            AllowExternalFunctions = false,
        };
        Assert.Equal(["", "", "0"],
            Run(config, "environment-variable('A'), environment-variable('B'), count(available-environment-variables())"));
    }
}
