// New in the port: checks the sequences and iterators against Saxon-HE's own Java.
// tools/reference/SequenceReference.java runs the Java classes on SequenceReference.inputs.txt,
// and on operations chosen by a small pseudo-random generator, and wrote what they answer to
// SequenceReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This runs the same operations on the port, in the same order and format, with the same
// generator, and expects the same answers. Keep the two in step.

using System.Globalization;
using System.Numerics;
using System.Text;
using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Ma.Zeno;
using Saxon.Numerics;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Value;

namespace Saxon.Tests.Om;

public class SequenceReferenceTests
{
    private readonly List<string> _out = [];

    private ulong _state = 20261205UL;

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Om");
        var expected = File.ReadAllLines(Path.Combine(dir, "SequenceReference.expected.txt"), Encoding.UTF8);

        Generate(File.ReadAllLines(Path.Combine(dir, "SequenceReference.inputs.txt"), Encoding.UTF8));

        var mismatches = new List<string>();
        var count = 0;
        for (var i = 0; i < Math.Max(expected.Length, _out.Count); i++)
        {
            var e = i < expected.Length ? expected[i] : "(nothing)";
            var a = i < _out.Count ? _out[i] : "(nothing)";
            if (e != a)
            {
                count++;
                if (mismatches.Count < 40)
                {
                    mismatches.Add($"line {i + 1}\n  Java: {e}\n  port: {a}");
                }
            }
        }
        Assert.True(count == 0, $"{count} differences from the Java:\n" + string.Join("\n", mismatches));
    }

    // The Java's 64-bit linear congruential generator.
    private int Next(int n)
    {
        _state = unchecked((_state * 6364136223846793005UL) + 1442695040888963407UL);
        return (int)((_state >> 33) % (ulong)n);
    }

    // Java's string conversion of what an operation answers.
    private static string J(object? v) => v switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "null",
    };

    private void Line(string op, Func<object?> o)
    {
        string r;
        try
        {
            r = J(o());
        }
        catch (XPathException e)
        {
            r = Err(e);
        }
#pragma warning disable CA1031 // Any other exception is "!other" on both sides.
        catch (Exception)
#pragma warning restore CA1031
        {
            r = "!other";
        }
        _out.Add(op + "\t" + r);
    }

    private static string Err(XPathException e) => "!" + (e.ErrorCodeQName?.LocalPart ?? string.Empty) + " " + e.Message;

    private static string Item(IItem? i) => i is null ? "null" : i.ToShortString();

    private static string Items(ISequenceIterator it)
    {
        var sb = new StringBuilder("[");
        IItem? i;
        while ((i = it.Next()) is not null)
        {
            if (sb.Length > 1)
            {
                sb.Append(", ");
            }
            sb.Append(Item(i));
        }
        return sb.Append(']').ToString();
    }

    private static string Show(IGroundedValue? v)
    {
        if (v is null)
        {
            return "null";
        }
        var shape = v is EmptySequence ? "empty" : v is IItem ? "item" : "seq";
        return shape + " " + Items(v.Iterate());
    }

    private static string Flags(ISequenceIterator it) =>
        "lpf=" + J(it is ILastPositionFinder)
        + " look=" + J(it is ILookaheadIterator)
        + " grounded=" + J(it is IGroundedIterator)
        + " rev=" + J(it is IReversibleIterator)
        + " focus=" + J(it is IFocusIterator)
        + " atomic=" + J(it is IAtomicIterator);

    private static IItem ParseItem(string t)
    {
        var v = t.Substring(2).Replace("\\s", " ").Replace("\\e", string.Empty);
        return t[0] switch
        {
            'i' => new Int64Value(long.Parse(v, CultureInfo.InvariantCulture)),
            's' => new StringValue(v),
            'u' => StringValue.MakeUntypedAtomic(StringView.Of(v)),
            'b' => BooleanValue.Get(bool.Parse(v)),
            'd' => new DoubleValue(v == "INF" ? double.PositiveInfinity : double.Parse(v, CultureInfo.InvariantCulture)),
            _ => throw new ArgumentException(t),
        };
    }

    // The bugs in the Java's subsequence() (SAXON-BUGS.md), skipped as the Java program skips them.
    private static bool KnownSubsequenceBug(string impl, int size, int start, int length)
    {
        var s = Math.Max(start, 0);
        return impl switch
        {
            "zeroOrMore" => s <= size && (length < 0 || (long)s + length > size),
            "extent" => s <= size && length < 0,
            "made" => size >= 2 && s <= size && length < 0,
            "atomicArray" => s > size || length < 0 || (long)s + length > int.MaxValue,
            _ => false,
        };
    }

    private void Generate(string[] lines)
    {
        var inputs = new List<List<IItem>>();
        foreach (var l in lines)
        {
            if (l.StartsWith("#", StringComparison.Ordinal) || l.Length == 0)
            {
                continue;
            }
            var list = new List<IItem>();
            if (l != "()")
            {
                foreach (var t in l.Split(' '))
                {
                    list.Add(ParseItem(t));
                }
            }
            inputs.Add(list);
        }
        for (var n = 0; n < inputs.Count; n++)
        {
            Sequences("[" + n + "]", inputs[n]);
        }
        Memo();
        Focus();
        Others();
        Ranges();
        Codepoints();
        Zeno();
    }

    private void Sequences(string p, List<IItem> list)
    {
        var size = list.Count;
        var atomics = list.Cast<AtomicValue>().ToList();
        var impls = new List<KeyValuePair<string, IGroundedValue>>
        {
            new("extent", new SequenceExtent<IItem>(list)),
            new("zeroOrMore", new ZeroOrMore<IItem>(list)),
            new("zeno", ZenoSequence.FromList(list)),
            new("atomicArray", new AtomicArray(atomics)),
            new("made", SequenceExtent.MakeSequenceExtent(list)),
        };
        if (size <= 1)
        {
            impls.Add(new("zeroOrOne", new ZeroOrOne<IItem>(size == 0 ? null : list[0])));
        }
        if (size == 1)
        {
            impls.Add(new("one", new One<IItem>(list[0])));
        }
        if (size >= 2)
        {
            var a = new SequenceExtent<IItem>(list.GetRange(0, size / 2));
            var b = new SequenceExtent<IItem>(list.GetRange(size / 2, size - (size / 2)));
            impls.Add(new("concat", a.Concatenate(b)));
        }
        int[][] subs =
        [
            [0, 0], [0, 1], [0, int.MaxValue], [1, int.MaxValue], [-1, 2], [-5, int.MaxValue],
            [1, 2], [2, 1], [size - 1, 1], [size, 1], [size + 1, 1], [1, size], [int.MinValue, int.MaxValue],
            [0, -1], [1, -1], [size, 0], [2, size],
        ];
        IGroundedValue end = new SequenceExtent<IItem>(new IItem[] { new StringValue("end"), new Int64Value(99) });
        foreach (var e in impls)
        {
            var q = p + " " + e.Key;
            var g = e.Value;
            Line(q + " length", () => g.Length);
            Line(q + " head", () => Item(g.Head()));
            for (var i = -1; i <= size; i++)
            {
                var ii = i;
                Line(q + " itemAt " + i, () => Item(g.ItemAt(ii)));
            }
            Line(q + " string", () => g.StringValue);
            Line(q + " unicode", () => g.UnicodeStringValue.ToString());
            Line(q + " ebv", () => g.EffectiveBooleanValue());
            Line(q + " reduce", () => Show(g.Reduce()));
            Line(q + " short", () => g.ToShortString());
            Line(q + " materialize", () => Show(g.Materialize()));
            Line(q + " items", () => Items(g.Iterate()));
            Line(q + " flags", () => Flags(g.Iterate()));
            Iterate(q, g.Iterate(), size, true);
            foreach (var s in subs)
            {
                if (!KnownSubsequenceBug(e.Key, size, s[0], s[1]))
                {
                    Line(q + " sub " + s[0] + " " + s[1], () => Show(g.Subsequence(s[0], s[1])));
                }
            }
            Line(q + " concat", () => Show(g.Concatenate(end)));
            Line(q + " concat2", () => Show(g.Concatenate(end, g)));
            Line(q + " concat0", () => Show(g.Concatenate()));
            Line(q + " tool string", () => SequenceTool.GetStringValue(g).ToString());
            Line(q + " tool stringify", () => SequenceTool.Stringify(g));
            Line(q + " tool length", () => SequenceTool.GetLength(g));
            for (var k = size - 1; k <= size + 1; k++)
            {
                var kk = k;
                Line(q + " tool hasLength " + k, () => SequenceTool.HasLength(g.Iterate(), kk));
                Line(q + " tool hasLength lazy " + k, () => SequenceTool.HasLength(new ConcatenatingIterator(g.Iterate(), EmptyIterator.Instance), kk));
            }
            Line(q + " tool sameLength", () => SequenceTool.SameLength(g.Iterate(), new ListIterator<IItem>(list)));
            Line(q + " tool sameLength lazy", () => SequenceTool.SameLength(new PrependIterator(new Int64Value(0), g.Iterate()), new ListIterator<IItem>(list)));
            Line(q + " tool asItem", () => Item(SequenceTool.AsItem(g)));
            Line(q + " tool asItem lazy", () => Item(SequenceTool.AsItem(new LazySequence(g.Iterate()))));
            Line(q + " tool grounded", () => Show(SequenceTool.ToGroundedValue(g.Iterate())));
            Line(q + " tool grounded lazy", () => Show(SequenceTool.ToGroundedValue(new ConcatenatingIterator(g.Iterate(), EmptyIterator.Instance))));
            Line(q + " tool itemAt 1", () => Item(SequenceTool.ItemAt(g, 1)));
            Line(q + " ebv iter", () => ExpressionTool.EffectiveBooleanValue(g.Iterate()));
            Line(q + " ebv head", () => ExpressionTool.EffectiveBooleanValue(g.Head()));
            Line(q + " atomizing", () => Items(new AtomizingIterator(g.Iterate())));
            Line(q + " untypedAtomizing", () => Items(new UntypedAtomizingIterator(g.Iterate())));
            Line(q + " lookahead", () =>
            {
                var la = LookaheadIteratorImpl.MakeLookaheadIterator(new ConcatenatingIterator(g.Iterate(), EmptyIterator.Instance));
                var sb = new StringBuilder();
                while (la.HasNext)
                {
                    sb.Append(Item(la.Next())).Append(';');
                }
                return sb.Append(J(la.Next() is null));
            });
        }
    }

    private void Iterate(string q, ISequenceIterator it, int size, bool residues)
    {
        var sb = new StringBuilder();
        for (var k = 0; k <= size + 1; k++)
        {
            if (it is ILastPositionFinder lpf && lpf.SupportsGetLength)
            {
                sb.Append("len=").Append(J(lpf.GetLength())).Append(' ');
            }
            if (it is ILookaheadIterator la && la.SupportsHasNext)
            {
                sb.Append("has=").Append(J(la.HasNext)).Append(' ');
            }
            if (residues && k <= size && it is IGroundedIterator gi && gi.IsActuallyGrounded)
            {
                sb.Append("res=").Append(Show(gi.GetResidue())).Append(' ');
            }
            var i = it.Next();
            sb.Append("next=").Append(Item(i)).Append(' ');
            if (i is not null && it is IFocusIterator fi)
            {
                sb.Append("pos=").Append(J(fi.Position)).Append(" cur=").Append(Item(fi.Current)).Append(' ');
            }
            sb.Append("| ");
        }
        Line(q + " steps", sb.ToString);
        if (it is not DescendingRangeIterator)
        {
            Line(q + " steps reverse", () => it is IReversibleIterator ri ? Items(ri.GetReverseIterator()) : "-");
        }
    }

    private sealed class Failing : ISequenceIterator
    {
        private int _n;

        public IItem? Next()
        {
            if (_n++ == 2)
            {
                throw new XPathException("boom", "FOER0000");
            }
            return new Int64Value(_n);
        }

        public void Dispose()
        {
        }
    }

    private static List<IItem> Ints(int from, int to)
    {
        var l = new List<IItem>();
        for (var i = from; i <= to; i++)
        {
            l.Add(new Int64Value(i));
        }
        return l;
    }

    private void Memo()
    {
        foreach (var size in new[] { 0, 1, 2, 5, 60, 120 })
        {
            var q = "memo " + size;
            var list = Ints(1, size);
            var m = new MemoSequence(new ListIterator<IItem>(list));
            Line(q + " itemAt 2", () => Item(m.ItemAt(2)));
            var a = m.Iterate();
            var b = m.Iterate();
            Line(q + " flags", () => Flags(a));
            Line(q + " a1", () => Item(a.Next()));
            Line(q + " b1", () => Item(b.Next()));
            Line(q + " b2", () => Item(b.Next()));
            Line(q + " a residue", () => Show(((IGroundedIterator)a).GetResidue()));
            Line(q + " a length", () => ((ILastPositionFinder)a).GetLength());
            Line(q + " a2", () => Item(a.Next()));
            Line(q + " a materialize", () => Show(((IGroundedIterator)a).Materialize()));
            Line(q + " a rest", () => Items(a));
            Line(q + " b rest", () => Items(b));
            Line(q + " head", () => Item(m.Head()));
            Line(q + " again flags", () => Flags(m.Iterate()));
            Line(q + " again", () => Items(m.Iterate()));
            Line(q + " again steps", () =>
            {
                var c = m.Iterate();
                var sb = new StringBuilder();
                for (var k = 0; k < size; k++)
                {
                    if (c is IGroundedIterator gi)
                    {
                        sb.Append(Show(gi.GetResidue())).Append(" / ");
                    }
                    sb.Append(Item(c.Next())).Append(" | ");
                }
                return sb;
            });
            foreach (var i in new[] { -1, 0, size - 1, size, size + 5 })
            {
                Line(q + " itemAt " + i, () => Item(m.ItemAt(i)));
            }
            Line(q + " materialize", () => Show(m.Materialize()));
            Line(q + " tool memo", () => Show(SequenceTool.ToMemoSequence(new ListIterator<IItem>(list)).Materialize()));
            Line(q + " tool lazy", () => Show(SequenceTool.ToLazySequence(new ListIterator<IItem>(list)).Materialize()));
            Line(q + " tool lazy kind", () => SequenceTool.ToLazySequence(new ConcatenatingIterator(new ListIterator<IItem>(list), EmptyIterator.Instance)) is LazySequence);
            Line(q + " tool memo kind", () => SequenceTool.ToMemoSequence(new ConcatenatingIterator(new ListIterator<IItem>(list), EmptyIterator.Instance)) is MemoSequence);
            Line(q + " unrepeatable", () => J(SequenceTool.IsUnrepeatable(m)) + " " + J(SequenceTool.IsUnrepeatable(new LazySequence(EmptyIterator.Instance))));
        }
        var e = new MemoSequence(EmptyIterator.Instance);
        Line("memo empty", () => Flags(e.Iterate()) + " " + Item(e.ItemAt(0)) + " " + Items(e.Iterate()));
        var f = new MemoSequence(new Failing());
        Line("memo failing 1", () => Item(f.ItemAt(1)));
        Line("memo failing 2", () => Item(f.ItemAt(2)));
        Line("memo failing 3", () => Item(f.ItemAt(1)));
        Line("memo failing 4", () => Item(f.ItemAt(3)));
        Line("memo failing 5", () => Items(f.Iterate()));
        var g = new MemoSequence(new Failing());
        Line("memo failing iter", () => Items(g.Iterate()));
        Line("memo failing iter again", () => Items(g.Iterate()));
        var lazy = new LazySequence(new ListIterator<IItem>(Ints(1, 3)));
        Line("lazy head", () => Item(lazy.Head()));
        Line("lazy again", () => Items(lazy.Iterate()));
        var lazy2 = new LazySequence(new ListIterator<IItem>(Ints(1, 3)));
        Line("lazy repeatable", () => Show((IGroundedValue)lazy2.MakeRepeatable()));
    }

    private void Focus()
    {
        foreach (var size in new[] { 0, 1, 3, 6 })
        {
            for (var kind = 0; kind < 3; kind++)
            {
                var list = Ints(1, size);
                ISequenceIterator @base = kind == 0 ? new ListIterator<IItem>(list)
                    : kind == 1 ? new ConcatenatingIterator(new ListIterator<IItem>(list.GetRange(0, size / 2)), new ListIterator<IItem>(list.GetRange(size / 2, size - (size / 2))))
                    : new ArrayIterator<IItem>(list.ToArray());
                var f = FocusTrackingIterator.Track(@base);
                var q = "focus " + size + " " + kind;
                Line(q + " flags", () => J(f.SupportsHasNext) + " " + J(f.IsActuallyGrounded));
                var sb = new StringBuilder();
                for (var k = 0; k <= size + 1; k++)
                {
                    if (k == size / 2)
                    {
                        sb.Append("last=").Append(J(f.GetLength())).Append(' ');
                    }
                    if (f.SupportsHasNext)
                    {
                        sb.Append("has=").Append(J(f.HasNext)).Append(' ');
                    }
                    var i = f.Next();
                    sb.Append(Item(i)).Append(" pos=").Append(J(f.Position)).Append(" cur=").Append(Item(f.Current)).Append(" | ");
                }
                Line(q + " steps", sb.ToString);
                var t = SequenceTool.FocusTracker(new ListIterator<IItem>(list));
                Line(q + " tracker", () => J(t is FocusTrackingIterator) + " " + J(t.GetLength()));
                var f2 = FocusTrackingIterator.Track(new ListIterator<IItem>(list));
                Line(q + " residue", () =>
                {
                    f2.Next();
                    return Show(f2.GetResidue());
                });
                var f3 = FocusTrackingIterator.Track(new ListIterator<IItem>(list));
                Line(q + " materialize", () => Show(f3.Materialize()));
            }
        }
    }

    private void Others()
    {
        IItem one = new Int64Value(1);
        IItem two = new StringValue("two");
        var t = new TwoItemIterator(one, two);
        Line("two flags", () => Flags(t));
        Iterate("two", t, 2, true);
        Line("two materialize", () => Show(new TwoItemIterator(one, two).Materialize()));
        Iterate("singleton", new SingletonIterator(one), 1, true);
        Line("singleton flags", () => Flags(new SingletonIterator(one)));
        Line("singleton make null", () => Flags(SingletonIterator.MakeIterator(null)));
        Line("singleton value", () => Item(new SingletonIterator(two).Value));
        Iterate("singleAtomic", SingleAtomicIterator.MakeIterator((AtomicValue)two), 1, true);
        Line("singleAtomic flags", () => Flags(SingleAtomicIterator.MakeIterator((AtomicValue)two)));
        Iterate("empty", EmptyIterator.Instance, 0, true);
        Line("empty flags", () => Flags(EmptyIterator.Instance) + " " + J(EmptyIterator.Instance.NextAtomizedValue()));
        Iterate("emptyAtomic", EmptyAtomicIterator.Instance, 0, true);
        Line("emptyAtomic flags", () => Flags(EmptyAtomicIterator.Instance));
        Line("emptyAtomic materialize", () => Show(EmptyAtomicIterator.Instance.Materialize()));
        Iterate("prepend", new PrependIterator(one, new ListIterator<IItem>(Ints(5, 7))), 4, true);
        Iterate("concat", new ConcatenatingIterator(new ListIterator<IItem>(Ints(1, 2)), new ListIterator<IItem>(Ints(3, 4))), 4, true);
        var arr = Ints(1, 6).ToArray();
        Iterate("array", new ArrayIterator<IItem>(arr), 6, true);
        Line("array flags", () => Flags(new ArrayIterator<IItem>(arr)));
        Iterate("array slice", new ArrayIterator<IItem>(arr, 2, 5), 3, false);
        Line("array slice materialize", () => Show(new ArrayIterator<IItem>(arr, 2, 5).Materialize()));
        Line("array slice reverse", () => Items(new ArrayIterator<IItem>(arr, 2, 5).GetReverseIterator()));
        int[][] slices = [[1, 3], [0, 2], [2, int.MaxValue], [3, 2], [1, 1], [4, 9], [-3, 2]];
        foreach (var s in slices)
        {
            Line("array makeSlice " + s[0] + " " + s[1], () => Items(new ArrayIterator<IItem>(arr).MakeSliceIterator(s[0], s[1])));
            Line("array slice makeSlice " + s[0] + " " + s[1], () => Items(new ArrayIterator<IItem>(arr, 2, 5).MakeSliceIterator(s[0], s[1])));
        }
        Iterate("list", new ListIterator<IItem>(Ints(1, 3)), 3, true);
        Line("list materialize", () => Show(new ListIterator<IItem>(Ints(1, 3)).Materialize()));
        var m1 = new ManualIterator(one);
        Line("manual 1", () => Flags(m1) + " " + J(m1.GetLength()) + " " + J(m1.HasNext) + " " + Item(m1.Next()) + " " + Item(m1.Current) + " " + J(m1.Position));
        Line("manual 1 reverse", () =>
        {
            var r = m1.GetReverseIterator();
            return Item(r.Current) + " " + J(r.Position) + " " + Show(r.Materialize()) + " " + Show(r.GetResidue());
        });
        var m2 = new ManualIterator(two, 3);
        Line("manual 2", () => Item(m2.Current) + " " + J(m2.Position));
        Line("manual 2 length", () => m2.GetLength());
        m2.SetLengthFinder(() => 5);
        m2.IncrementPosition();
        Line("manual 2 after", () => J(m2.GetLength()) + " " + J(m2.Position) + " " + J(m2.HasNext));
        m2.Position = 5;
        m2.SetContextItem(one);
        Line("manual 2 end", () => J(m2.Position) + " " + J(m2.HasNext) + " " + Item(m2.Current));
        var m3 = new ManualIterator();
        Line("manual 3", () => Item(m3.Current) + " " + J(m3.Position));
        var z = new ZeroOrOne<IItem>(null);
        Line("zeroOrOne empty", () => Show(z) + " " + J(z.Length) + " " + J(z.EffectiveBooleanValue()) + " [" + z.StringValue + "] " + z);
        Line("zeroOrOne toString", () => new ZeroOrOne<IItem>(two).ToString());
        Line("zeroOrMore toString", () => new ZeroOrMore<IItem>(Ints(1, 3)) + " " + new ZeroOrMore<IItem>(new List<IItem>()));
        Line("extent toString", () => new SequenceExtent<IItem>(Ints(1, 3)) + " " + new SequenceExtent<IItem>(new List<IItem>()));
        Line("extent sub-extent", () => Show(new SequenceExtent<IItem>(new SequenceExtent<IItem>(Ints(1, 6)), 2, 3)));
        Line("extent reverse", () => Items(new SequenceExtent<IItem>(Ints(1, 4)).ReverseIterate()));
        Line("zeroOrMore reverse", () => Items(new ZeroOrMore<IItem>(Ints(1, 4)).ReverseIterate()));
        Line("zeroOrMore from", () => Show(ZeroOrMore.FromSequenceIterator<IItem>(new ListIterator<IItem>(Ints(1, 3)))));
        Line("oneOrMore", () => Show(OneOrMore.MakeOneOrMore(new SequenceExtent<IItem>(Ints(1, 3)))));
        Line("oneOrMore empty", () => Show(OneOrMore.MakeOneOrMore(EmptySequence.Instance)));
        Line("one", () => Show(One.OfBoolean(true)) + " " + Show(One.OfString("a")) + " " + Show(One.OfInteger(-3)) + " " + Show(One.OfDouble(0.5)));
        Line("atomicArray iter", () => Show(new AtomicArray(new ListIterator<IItem>(Ints(1, 3)))));
        Line("itemOrEmpty", () => Show(SequenceTool.ItemOrEmpty(null)) + " " + Show(SequenceTool.ItemOrEmpty(one)));
        Line("wrapper", () => Items(new IteratorWrapper(Ints(1, 3).GetEnumerator())));
        Line("ebv function-free errors", () => ExpressionTool.EffectiveBooleanValue(new ListIterator<IItem>(new IItem[] { new DateValue(2024, 1, 1) })));
        Line("ebv date item", () => ExpressionTool.EffectiveBooleanValue(new DateValue(2024, 1, 1)));
        Line("ebv two strings", () => ExpressionTool.EffectiveBooleanValue(new ListIterator<IItem>(new IItem[] { new StringValue("a"), new StringValue("b") })));
        Line("ebv two numbers", () => ExpressionTool.EffectiveBooleanValue(new ListIterator<IItem>(new IItem[] { new DoubleValue(1), new StringValue("b") })));
        Line("ebv two booleans", () => ExpressionTool.EffectiveBooleanValue(new ListIterator<IItem>(new IItem[] { BooleanValue.True, BooleanValue.True })));
        Line("ebv null", () => ExpressionTool.EffectiveBooleanValue((IItem?)null));
        Line("ebv decimal", () => J(ExpressionTool.EffectiveBooleanValue(new BigDecimalValue(BigDecimal.Parse("0.0")))) + " " + J(ExpressionTool.EffectiveBooleanValue(new BigDecimalValue(BigDecimal.Parse("0.5")))));
    }

    private void Ranges()
    {
        long[][] specs = [[1, 1, 5], [5, -1, 1], [3, 1, 3], [-2, 1, 2], [0, -1, -4], [7, 1, 8]];
        foreach (var s in specs)
        {
            var r = new IntegerRange(s[0], s[1], s[2]);
            var q = "range " + s[0] + " " + s[1] + " " + s[2];
            var size = r.Length;
            Line(q + " basics", () => r + " " + J(r.Start) + " " + J(r.Step) + " " + J(r.End) + " " + J(size) + " " + Item(r.Head()));
            Line(q + " string", () => r.StringValue);
            Line(q + " ebv", () => r.EffectiveBooleanValue());
            Line(q + " reduce", () => Show(r.Reduce()));
            Line(q + " items", () => Items(r.Iterate()));
            if (s[1] > 0)
            {
                Line(q + " iterable", () =>
                {
                    var sb = new StringBuilder();
                    foreach (var v in r)
                    {
                        sb.Append(v).Append(' ');
                    }
                    return sb;
                });
            }
            for (var i = -1; i <= size; i++)
            {
                var ii = i;
                Line(q + " itemAt " + i, () => Item(r.ItemAt(ii)));
            }
            Line(q + " flags", () => Flags(r.Iterate()));
            Iterate(q, r.Iterate(), size, false);
            Line(q + " materialize", () => ((IGroundedIterator)r.Iterate()).Materialize().ToString());
            if (s[1] > 0)
            {
                int[][] subs = [[0, 1], [1, 2], [0, int.MaxValue], [2, int.MaxValue], [-1, 2], [size, 1], [0, 0], [1, -1]];
                foreach (var sub in subs)
                {
                    Line(q + " sub " + sub[0] + " " + sub[1], () =>
                    {
                        var v = r.Subsequence(sub[0], sub[1]);
                        return v.GetType().Name + " " + Show(v);
                    });
                }
            }
            foreach (var n in new NumericValue[] { new Int64Value(3), new Int64Value(9), new DoubleValue(2.0), new DoubleValue(2.5), new BigDecimalValue(BigDecimal.Parse("-2.0")), new FloatValue(1e30f) })
            {
                Line(q + " containsEq " + n, () => ((RangeIterator)r.Iterate()).ContainsEq(n));
            }
        }
        Line("range bad step", () => new IntegerRange(1, 0, 5));
        Line("range bad end", () => new IntegerRange(5, 1, 1));
        Line("range too long", () => new IntegerRange(0, 1, 1L << 40));
        var big = IntegerValue.MakeIntegerValue(new BigInteger(long.MaxValue) + BigInteger.One);
        var big3 = IntegerValue.MakeIntegerValue(new BigInteger(long.MaxValue) + new BigInteger(4));
        IntegerValue?[][] makes =
        [
            [new Int64Value(1), new Int64Value(5)], [new Int64Value(5), new Int64Value(1)], [new Int64Value(2), new Int64Value(2)],
            [big, big3], [new Int64Value(long.MaxValue - 1), big], [big3, big], [new Int64Value(1), new Int64Value(1L << 40)], [null, new Int64Value(1)],
        ];
        foreach (var mk in makes)
        {
            var q = "make " + J(mk[0]) + " " + J(mk[1]);
            Line(q, () =>
            {
                var it = AscendingRangeIterator.MakeRangeIterator(mk[0], Int64Value.PlusOne, mk[1]);
                return it.GetType().Name + " " + Flags(it);
            });
            Line(q + " steps", () =>
            {
                var it = AscendingRangeIterator.MakeRangeIterator(mk[0], Int64Value.PlusOne, mk[1]);
                Iterate(q, it, 6, false);
                return string.Empty;
            });
            Line(q + " range", () =>
            {
                var it = (RangeIterator)AscendingRangeIterator.MakeRangeIterator(mk[0], Int64Value.PlusOne, mk[1]);
                return it.First + " " + it.Last + " " + it.Min + " " + it.Max + " " + it.Step + " " + J(it.ContainsEq(new Int64Value(3))) + " " + J(it.ContainsEq(big));
            });
        }
        Line("make step 0", () => Items(AscendingRangeIterator.MakeRangeIterator(new Int64Value(1), Int64Value.Zero, new Int64Value(5))));
    }

    private void Codepoints()
    {
        string[] strings = ["", "abc", "é😀x", "😀😁"];
        for (var i = 0; i < strings.Length; i++)
        {
            var s = strings[i];
            Line("codepoints " + i, () => Items(new StringValue(s).IterateCharacters()));
        }
    }

    private void Zeno()
    {
        var chain = new ZenoChain<int>();
        var other = new ZenoChain<int>().AddAll([900, 901, 902]);
        var counter = 0;
        for (var step = 0; step < 600; step++)
        {
            var size = chain.Count;
            var op = Next(10);
            string desc;
            try
            {
                switch (op)
                {
                    case 0:
                    case 1:
                    case 2:
                        desc = "add";
                        chain = chain.Add(counter++);
                        break;
                    case 3:
                        desc = "prepend";
                        chain = chain.Prepend(counter++);
                        break;
                    case 4:
                        {
                            var n = Next(size + 1);
                            desc = "insert " + n;
                            chain = chain.Insert(n, counter++);
                            break;
                        }
                    case 5:
                        {
                            var n = size == 0 ? 0 : Next(size);
                            desc = "remove " + n;
                            chain = chain.Remove(n);
                            break;
                        }
                    case 6:
                        {
                            var n = size == 0 ? 0 : Next(size);
                            desc = "replace " + n;
                            chain = chain.Replace(n, counter++);
                            break;
                        }
                    case 7:
                        {
                            var a = Next(size + 1);
                            var b = a + Next(size - a + 1);
                            desc = "subList " + a + " " + b;
                            if (b - a < 3 && size > 40)
                            {
                                desc += " (kept)";
                                chain.SubList(a, b);
                            }
                            else
                            {
                                chain = chain.SubList(a, b);
                            }
                            break;
                        }
                    case 8:
                        desc = "concat";
                        chain = chain.Concat(other);
                        other = other.Add(counter++);
                        break;
                    default:
                        desc = "concat self";
                        if (size < 300)
                        {
                            chain = chain.Concat(chain);
                        }
                        break;
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                desc = "!index";
            }
            var c = chain;
            Line("zeno " + step + " " + desc, () => J(c.Count) + " " + J(c.IsEmpty) + " " + J(c.IsSingleton) + " " + (c.IsEmpty ? string.Empty : c.ShowMetrics()));
            if (step % 25 == 0)
            {
                Line("zeno " + step + " items", c.ToString);
                Line("zeno " + step + " get", () =>
                {
                    var sb = new StringBuilder();
                    for (var i = 0; i < c.Count; i += 7)
                    {
                        sb.Append(J(c[i])).Append(' ');
                    }
                    return sb;
                });
            }
        }
        var cc = chain;
        Line("zeno get -1", () => cc[-1]);
        Line("zeno get size", () => cc[cc.Count]);
        Line("zeno subList bad", () => cc.SubList(3, 1));
        Line("zeno remove bad", () => cc.Remove(cc.Count));
        Line("zeno insert bad", () => cc.Insert(cc.Count + 1, 0));
        Line("zeno empty metrics", () => new ZenoChain<int>().ShowMetrics());
        var l = Ints(1, 40);
        var zs = ZenoSequence.FromList(l);
        Line("zenoseq append", () => Show(zs.Append(new StringValue("x")).Subsequence(38, 5)));
        Line("zenoseq appendSequence", () => Show(new ZenoSequence().AppendSequence(zs).Subsequence(0, 2)) + " " + Show(zs.AppendSequence(EmptySequence.Instance).Subsequence(39, 9))
            + " " + Show(zs.AppendSequence(new Int64Value(77)).Subsequence(39, 9)) + " " + Show(zs.AppendSequence(zs).Subsequence(38, 4))
            + " " + Show(zs.AppendSequence(new SequenceExtent<IItem>(Ints(5, 6))).Subsequence(39, 9)));
        Line("zenoseq join", () => Show(ZenoSequence.Join([zs.Subsequence(0, 2), new Int64Value(0), EmptySequence.Instance, ZenoSequence.FromList(Ints(7, 8))])));
        Line("zenoseq fromGrounded", () => Show(ZenoSequence.FromGroundedValue(new SequenceExtent<IItem>(Ints(1, 3)))) + " " + J(ZenoSequence.FromGroundedValue(zs) == zs));
        Line("zenoseq sub", () => Show(zs.Subsequence(5, 3)) + " " + Show(zs.Subsequence(5, 1)) + " " + Show(zs.Subsequence(1, 39)));
    }
}
