// New in the port: tests of the .NET shape of the sequences and iterators (net.sf.saxon.om,
// tree.iter, the range iterators and ma.zeno), and of where the port deliberately differs from
// the Java (ARCHITECTURE.md, "Differences"; SAXON-BUGS.md). SequenceReferenceTests checks the
// behaviour against the Java itself.

using System.Numerics;
using Sagain.Expr;
using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Tests.Om;

public class SequenceTests
{
    private static List<IItem> Ints(int from, int to)
    {
        var l = new List<IItem>();
        for (var i = from; i <= to; i++)
        {
            l.Add(new Int64Value(i));
        }
        return l;
    }

    private static List<AtomicValue> AtomicInts(int from, int to) => Ints(from, to).Cast<AtomicValue>().ToList();

    private static string Text(IGroundedValue v) => v.StringValue;

    private static string Read(ISequenceIterator it) => string.Join(" ", it.AsEnumerable().Select(i => i.StringValue));

    // Java bug not kept: ZeroOrMore.subsequence() calls List.subList(start, start + length),
    // which throws when the length goes past the end (even Integer.MAX_VALUE) or is negative.
    [Fact]
    public void ZeroOrMoreSubsequenceFollowsTheContract()
    {
        var seq = new ZeroOrMore<IItem>(Ints(1, 5));

        Assert.Equal("2 3 4 5", Text(seq.Subsequence(1, int.MaxValue)));
        Assert.Equal("2 3 4 5", Text(seq.Subsequence(1, 10)));
        Assert.Same(EmptySequence.Instance, seq.Subsequence(1, -1));
        Assert.Same(EmptySequence.Instance, seq.Subsequence(6, 1));
    }

    // Java bug not kept: SequenceExtent.Of.subsequence() throws for a negative length.
    [Fact]
    public void SequenceExtentSubsequenceOfANegativeLengthIsEmpty()
    {
        var seq = new SequenceExtent<IItem>(Ints(1, 5));

        Assert.Same(EmptySequence.Instance, seq.Subsequence(1, -1));
        Assert.Same(EmptySequence.Instance, seq.Subsequence(0, int.MinValue));
        Assert.Equal("4 5", Text(seq.Subsequence(1, int.MaxValue).Subsequence(2, int.MaxValue)));
    }

    // Java bug not kept: AtomicArray.subsequence() throws for a start past the end, a negative
    // length, and a length that overflows when added to the start.
    [Fact]
    public void AtomicArraySubsequenceFollowsTheContract()
    {
        var seq = new AtomicArray(AtomicInts(1, 5));

        Assert.Equal("2 3 4 5", Text(seq.Subsequence(1, int.MaxValue)));
        Assert.Equal(0, seq.Subsequence(7, 1).Length);
        Assert.Equal(0, seq.Subsequence(1, -1).Length);
        Assert.Equal("3 4", Text(seq.Subsequence(2, 2)));
    }

    // Java bugs not kept: IntegerRange's constructor doesn't move the end back to the last
    // integer of the range (operator precedence), its Iterable ignores the step (and gives
    // nothing for a negative one), and subsequence() ignores the step.
    [Fact]
    public void IntegerRangeWithAStepOtherThanOneWorks()
    {
        var r = new IntegerRange(1, 2, 10);

        Assert.Equal(9, r.End);
        Assert.Equal("(1 by 2 to 9)", r.ToString());
        Assert.Equal(5, r.Length);
        Assert.Equal([1L, 3L, 5L, 7L, 9L], r.Select(v => ((IntegerValue)v).ToLong()));
        Assert.Equal("1 3 5 7 9", Read(r.Iterate()));
        Assert.Equal("3 5", Text(new IntegerRange(1, 2, 9).Subsequence(1, 2)));
        Assert.Equal("5 7 9", Text(new IntegerRange(1, 2, 9).Subsequence(2, int.MaxValue)));
    }

    [Fact]
    public void ADescendingIntegerRangeEnumeratesAndSubsequences()
    {
        var r = new IntegerRange(5, -1, 1);

        Assert.Equal([5L, 4L, 3L, 2L, 1L], r.Select(v => ((IntegerValue)v).ToLong()));
        Assert.Equal("4 3", Text(r.Subsequence(1, 2)));
        Assert.Equal("1", Text(r.Subsequence(4, 9)));
        Assert.Same(EmptySequence.Instance, r.Subsequence(5, 1));
    }

    // Java bug not kept: the range iterators' getResidue() includes the integer last read (or,
    // before the first, one before the start), and getLength() ignores the step.
    [Fact]
    public void RangeIteratorResiduesAreTheIntegersNotYetRead()
    {
        var up = new AscendingRangeIterator(1, 1, 5);
        Assert.Equal("1 2 3 4 5", Text(up.GetResidue()));
        up.Next();
        up.Next();
        Assert.Equal("3 4 5", Text(up.GetResidue()));
        Assert.Equal(3, up.Next()!.ToLong());

        var down = new DescendingRangeIterator(5, 1, 1);
        down.Next();
        down.Next();
        Assert.Equal("3 2 1", Text(down.GetResidue()));
        Read(down);
        Assert.Same(EmptySequence.Instance, down.GetResidue());

        Assert.Equal(5, new AscendingRangeIterator(1, 2, 10).GetLength());
        Assert.Equal(5, new DescendingRangeIterator(10, 2, 1).GetLength());
    }

    // Java bug not kept: DescendingRangeIterator.getReverseIterator() starts at the largest
    // integer going up, so it's empty.
    [Fact]
    public void ADescendingRangeReversesToAnAscendingOne()
    {
        Assert.Equal("1 2 3 4 5", Read(new DescendingRangeIterator(5, 1, 1).GetReverseIterator()));
        Assert.Equal("5 4 3 2 1", Read(new AscendingRangeIterator(1, 1, 5).GetReverseIterator()));
    }

    // Java bug not kept: BigRangeIterator.getResidue() calls SequenceExtent.makeResidue(this),
    // which calls getResidue() again, until the stack overflows.
    [Fact]
    public void BigRangeIteratorResidueIsTheIntegersNotYetRead()
    {
        var start = new BigInteger(long.MaxValue);
        var it = new BigRangeIterator(start, BigInteger.One, start + 3);
        it.Next();

        Assert.Equal("9223372036854775808 9223372036854775809 9223372036854775810", Text(it.GetResidue()));
        Assert.Equal("9223372036854775808", it.Next()!.StringValue);
    }

    // Java bug not kept: ArrayIterator.Of.getResidue() adds the start of the slice to the
    // position (which already counts from the array's start), and throws after the end.
    [Fact]
    public void ArrayIteratorResidueOfASliceIsTheItemsNotYetRead()
    {
        var items = Ints(1, 6).ToArray();
        var slice = new ArrayIterator<IItem>(items, 2, 5);

        Assert.Equal("3 4 5", Text(slice.GetResidue()));
        slice.Next();
        Assert.Equal("4 5", Text(slice.GetResidue()));
        Read(slice);
        Assert.Same(EmptySequence.Instance, slice.GetResidue());
        Assert.Equal(6, slice.Array.Length);
    }

    // Java bug not kept: ListIterator.Of.current() throws before the first item and keeps the
    // last item after the end; FocusIterator says null for both.
    [Fact]
    public void ListIteratorCurrentIsNullBeforeTheFirstItemAndAfterTheEnd()
    {
        var it = new ListIterator<IItem>(Ints(1, 2));

        Assert.Null(it.Current);
        Assert.Equal(0, it.Position);
        it.Next();
        Assert.Equal("1", it.Current!.StringValue);
        it.Next();
        Assert.Equal("2", it.Current!.StringValue);
        Assert.Null(it.Next());
        Assert.Null(it.Current);
        Assert.Equal(2, it.Position);
        Assert.Null(it.Next());
    }

    [Fact]
    public void AnIteratorCanBeReadWithForeachAndLinq()
    {
        var seq = new SequenceExtent<IItem>(Ints(1, 5));

        Assert.Equal(15L, seq.Iterate().AsEnumerable().Sum(i => ((IntegerValue)i).ToLong()));
        Assert.Equal(["1", "2", "3", "4", "5"], seq.Items().Select(i => i.StringValue));
        Assert.Equal(["1", "2", "3", "4", "5"], seq.Items().Select(i => i.StringValue));
        Assert.Empty(EmptySequence.Instance.Items());
    }

    [Fact]
    public void StoppingAForeachEarlyClosesTheIterator()
    {
        var tracking = new ClosingIterator(new ListIterator<IItem>(Ints(1, 5)));

        foreach (var item in tracking.AsEnumerable())
        {
            if (item.StringValue == "2")
            {
                break;
            }
        }

        Assert.True(tracking.Closed);
    }

    [Fact]
    public void AnAtomicValueIsASequenceOfItself()
    {
        var v = new Int64Value(7);

        using var it = v.Iterate();
        Assert.Same(v, it.Next());
        Assert.Null(it.Next());
        Assert.Same(v, v.Materialize());
        Assert.Same(v, v.MakeRepeatable());
        Assert.Equal("7 8", Text(v.Concatenate(new Int64Value(8))));
    }

    [Fact]
    public void ConcatenatingTheEmptySequenceGivesTheOther()
    {
        var other = new SequenceExtent<IItem>(Ints(1, 3));

        Assert.Same(other, EmptySequence.Instance.Concatenate(other));
        Assert.Same(EmptySequence.Instance, EmptySequence.Instance.Concatenate());
        Assert.IsType<ZenoSequence>(EmptySequence.Instance.Concatenate(other, other));
    }

    [Fact]
    public void ALazySequenceCanBeReadOnce()
    {
        var lazy = new LazySequence(new ListIterator<IItem>(Ints(1, 3)));

        Assert.Equal("1 2 3", Read(lazy.Iterate()));
        Assert.Throws<InvalidOperationException>(() => lazy.Iterate());
    }

    [Fact]
    public void ZeroOrOneEmptyIsShared()
    {
        Assert.Same(ZeroOrOne.Empty<IItem>(), ZeroOrOne.Empty<IItem>());
        Assert.Equal(0, ZeroOrOne.Empty<StringValue>().Length);
        Assert.Throws<ArgumentNullException>(() => new One<IItem>(null!));
        Assert.Throws<ArgumentException>(() => new OneOrMore<IItem>([]));
    }

    [Fact]
    public void ZenoChainsShareSegmentsAndDontChange()
    {
        var a = new ZenoChain<int>().AddAll(Enumerable.Range(0, 100));
        var b = a.Add(100);
        var c = a.Remove(0);

        Assert.Equal(100, a.Count);
        Assert.Equal(101, b.Count);
        Assert.Equal(99, c.Count);
        Assert.Equal(1, c[0]);
        Assert.Equal(Enumerable.Range(0, 100), a);
        Assert.Throws<ArgumentOutOfRangeException>(() => a[100]);
    }

    private sealed class ClosingIterator(ISequenceIterator inner) : ISequenceIterator
    {
        public bool Closed { get; private set; }

        public IItem? Next() => inner.Next();

        public void Dispose()
        {
            Closed = true;
            inner.Dispose();
        }
    }
}
