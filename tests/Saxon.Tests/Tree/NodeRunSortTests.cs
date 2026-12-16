// New in the port: tests of NodeRunSort, the sort behind DocumentOrderIterator. Each test checks
// the sort against the plain answer: the distinct nodes, in document order.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Expr.Sort;
using Sagain.Om;

namespace Sagain.Tests.Tree;

public class NodeRunSortTests
{
    private static readonly IGNode[] Nodes = MakeNodes();

    private static IGNode[] MakeNodes()
    {
        var processor = new Processor(false);
        var xml = "<r>" + string.Concat(Enumerable.Range(0, 60).Select(i => $"<a n='{i}'><b/>t{i}<c/></a>")) + "</r>";
        var doc = processor.NewDocumentBuilder().Build(new StringReader(xml));
        var all = processor.NewXPathCompiler().Evaluate("//node() | //@*", doc);
        return all.Select(item => (IGNode)((XdmNode)item).Implementation).ToArray();
    }

    private static List<IGNode> Expected(IEnumerable<IGNode> input) =>
        input.Distinct().OrderBy(n => Array.IndexOf(Nodes, n)).ToList();

    private static void Check(List<IGNode> input)
    {
        var expected = Expected(input);
        var sorted = NodeRunSort.SortDistinct([.. input], LocalOrderComparer.Instance);
        Assert.Equal(expected, sorted);
    }

    [Fact]
    public void NodesInOrderStayAsTheyAre() => Check([.. Nodes]);

    [Fact]
    public void NodesInReverseOrderAreReversed() => Check([.. Enumerable.Reverse(Nodes)]);

    [Fact]
    public void OverlappingRunsAreMergedWithoutDuplicates()
    {
        // As $items/preceding::x gives: for each item, every node before it, in order.
        var input = new List<IGNode>();
        for (var end = 0; end < Nodes.Length; end += 17)
        {
            input.AddRange(Nodes.Take(end));
        }
        Check(input);
    }

    [Fact]
    public void InterleavedRunsAreMerged()
    {
        // Runs that take turns node by node, and runs that take turns in long blocks (searched).
        Check([.. Nodes.Where((_, i) => i % 2 == 0), .. Nodes.Where((_, i) => i % 2 == 1)]);
        Check([.. Nodes.Where((_, i) => i / 20 % 2 == 0), .. Nodes.Where((_, i) => i / 20 % 2 == 1)]);
    }

    [Fact]
    public void EmptyAndSingleInputs()
    {
        Check([]);
        Check([Nodes[3]]);
        Check([Nodes[3], Nodes[3]]);
        Check([Nodes[4], Nodes[3], Nodes[3], Nodes[4]]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void RandomInputsAreSorted(int seed)
    {
        var random = new Random(seed);
        for (var trial = 0; trial < 200; trial++)
        {
            var input = new List<IGNode>();
            var pieces = random.Next(1, 12);
            for (var p = 0; p < pieces; p++)
            {
                // a run in order, a run in reverse order, or nodes in no order
                var start = random.Next(Nodes.Length);
                var length = random.Next(0, Math.Min(80, Nodes.Length - start) + 1);
                var run = Nodes.Skip(start).Take(length);
                switch (random.Next(3))
                {
                    case 0:
                        input.AddRange(run);
                        break;
                    case 1:
                        input.AddRange(run.Reverse());
                        break;
                    default:
                        input.AddRange(run.OrderBy(_ => random.Next()));
                        break;
                }
            }
            Check(input);
        }
    }
}
