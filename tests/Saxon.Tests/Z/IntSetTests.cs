// New in the port: tests of the integer sets in net.sf.saxon.z, mainly the Java bugs the port
// doesn't keep (SAXON-BUGS.md, 35 to 41). Each wrong answer quoted here is what the Java
// reference build gave.

using System.Reflection;
using Sagain.Regex;
using Sagain.Z;

namespace Sagain.Tests.Z;

public class IntSetTests
{
    // Bug 35: the Java throws ArrayIndexOutOfBoundsException.
    [Fact]
    public void IntArraySetAddsAndRemovesInTheMiddle()
    {
        var s = IntArraySet.Make([1, 3], 2);
        Assert.True(s.Add(2));
        Assert.Equal([1, 2, 3], s.Members());
        Assert.False(s.Add(2));

        var t = IntArraySet.Make([1, 2, 3], 3);
        Assert.True(t.Remove(2));
        Assert.Equal([1, 3], t.Members());
        Assert.False(t.Remove(2));
        Assert.True(t.Remove(1));
        Assert.Equal([3], t.Members());
    }

    // Bug 36: the Java gives 11, 16 and 0.
    [Fact]
    public void IntRangeSetCountsWhatItHolds()
    {
        var r = new IntRangeSet();
        r.AddRange(10, 20);
        r.AddRange(1, 5);
        Assert.Equal(16, r.Size);

        var r2 = new IntRangeSet();
        r2.AddRange(1, 5);
        r2.AddRange(30, 40);
        r2.AddRange(10, 20);
        Assert.Equal(27, r2.Size);
        Assert.Equal(27, r2.Members().Count());

        var copy = new IntRangeSet(r2);
        Assert.Equal(27, copy.Size);

        r2.Clear();
        Assert.Equal(0, r2.Size);
        Assert.True(r2.IsEmpty);
    }

    // Bug 37: the Java gives size 0 and says the block is empty.
    [Fact]
    public void IntBlockSetSizeCountsBothEnds()
    {
        var b = new IntBlockSet(5, 5);
        Assert.Equal(1, b.Size);
        Assert.False(b.IsEmpty);
        Assert.Equal(11, new IntBlockSet(10, 20).Size);
    }

    // Bug 38: the Java's add(3) says false although it added 3.
    [Fact]
    public void IntComplementSetAddSaysWhetherItAdded()
    {
        var c = new IntComplementSet(IntHashSet.Of(3));
        Assert.True(c.Add(3));
        Assert.True(c.Contains(3));
        Assert.False(c.Add(3));
    }

    // Bug 39: the Java says a complement of nothing doesn't contain everything.
    [Fact]
    public void IntComplementSetOfNothingContainsEverything()
    {
        Assert.True(new IntComplementSet(new IntHashSet()).ContainsAll(IntUniversalSet.Instance));
        Assert.False(new IntComplementSet(IntHashSet.Of(1)).ContainsAll(IntUniversalSet.Instance));
    }

    // Bug 41: the Java gives "[m-pm-p[".
    [Fact]
    public void OpCharClassDisplaysEachRange()
    {
        var op = new OpCharClass(new IntSetPredicate(new IntRangeSet(['a', 'm'], ['c', 'p'])));
        Assert.Equal("[a-cm-p]", op.Display());
    }
}

// Bug 40's test replaces the standard error stream, which is global: it runs on its own, so that
// warnings from tests running alongside don't land in what it captures.
[CollectionDefinition(nameof(StandardErrorTests), DisableParallelization = true)]
public class StandardErrorDefinition
{
}

[Collection(nameof(StandardErrorTests))]
public class StandardErrorTests
{
    // Bug 40: the Java writes "Loading <block>" to standard error 331 times.
    [Fact]
    public void UnicodeBlocksWritesNothingToStandardError()
    {
        var build = typeof(UnicodeBlocks).GetMethod("Build", BindingFlags.NonPublic | BindingFlags.Static)!;
        var saved = Console.Error;
        var captured = new StringWriter();
        try
        {
            Console.SetError(captured);
            var blocks = (Dictionary<string, IntSet>)build.Invoke(null, null)!;
            Assert.True(blocks.ContainsKey("BasicLatin"));
        }
        finally
        {
            Console.SetError(saved);
        }
        Assert.Equal("", captured.ToString());
    }
}
