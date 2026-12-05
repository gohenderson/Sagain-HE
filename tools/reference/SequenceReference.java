// New in the port: not a port of a Saxon file. It runs Saxon-HE's own Java sequences and
// iterators (net.sf.saxon.om, net.sf.saxon.tree.iter, the range iterators of net.sf.saxon.expr,
// net.sf.saxon.value.SequenceExtent and IntegerRange, and net.sf.saxon.ma.zeno) on the sequences
// in tests/Saxon.Tests/Om/SequenceReference.inputs.txt, and on operations chosen by a small
// pseudo-random generator that the C# test reproduces exactly, and prints what they answer, one
// "operation<TAB>result" line each.
// tests/Saxon.Tests/Om/SequenceReferenceTests.cs runs the same operations on the C# port and
// checks it answers the same. CI's Java job runs this and fails if the committed
// SequenceReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp java/target/saxon-he-reference-13.1.jar tools/reference/SequenceReference.java \
//       tests/Saxon.Tests/Om/SequenceReference.inputs.txt > tests/Saxon.Tests/Om/SequenceReference.expected.txt
//
// Keep it in step with SequenceReferenceTests.cs: same operations, same order, same formatting.
//
// Calls that hit a bug in the Java (SAXON-BUGS.md) are skipped here and in the C# test alike,
// by the known*Bug methods; the port's own tests (SequenceTests.cs) cover what it does instead.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.expr.AscendingRangeIterator;
import net.sf.saxon.expr.LastPositionFinder;
import net.sf.saxon.expr.parser.ExpressionTool;
import net.sf.saxon.ma.zeno.ZenoChain;
import net.sf.saxon.ma.zeno.ZenoSequence;
import net.sf.saxon.om.*;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.tree.iter.*;
import net.sf.saxon.tree.iter.ListIterator;
import net.sf.saxon.value.*;

import java.math.BigDecimal;
import java.math.BigInteger;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

public class SequenceReference {

    interface Op {
        Object get() throws Exception;
    }

    private static final StringBuilder out = new StringBuilder();

    // A 64-bit linear congruential generator (Knuth's MMIX constants); the C# test has the same.
    static long state = 20261205L;

    static int next(int n) {
        state = state * 6364136223846793005L + 1442695040888963407L;
        return (int) ((state >>> 33) % n);
    }

    static void line(String op, Op o) {
        String r;
        try {
            Object v = o.get();
            r = v == null ? "null" : v.toString();
        } catch (XPathException e) {
            r = err(e);
        } catch (UncheckedXPathException e) {
            r = err(e.getXPathException());
        } catch (Exception e) {
            r = "!other";
        }
        out.append(op).append('\t').append(r).append('\n');
    }

    static String err(XPathException e) {
        return "!" + (e.getErrorCodeQName() == null ? "" : e.getErrorCodeQName().getLocalPart()) + " " + e.getMessage();
    }

    static String item(Item i) {
        return i == null ? "null" : i.toShortString();
    }

    static String items(SequenceIterator it) {
        StringBuilder sb = new StringBuilder("[");
        Item i;
        while ((i = it.next()) != null) {
            if (sb.length() > 1) {
                sb.append(", ");
            }
            sb.append(item(i));
        }
        return sb.append(']').toString();
    }

    static String show(GroundedValue v) {
        if (v == null) {
            return "null";
        }
        String shape = v instanceof EmptySequence ? "empty" : v instanceof Item ? "item" : "seq";
        return shape + " " + items(v.iterate());
    }

    static String flags(SequenceIterator it) {
        return "lpf=" + (it instanceof LastPositionFinder)
                + " look=" + (it instanceof LookaheadIterator)
                + " grounded=" + (it instanceof GroundedIterator)
                + " rev=" + (it instanceof ReversibleIterator)
                + " focus=" + (it instanceof FocusIterator)
                + " atomic=" + (it instanceof AtomicIterator);
    }

    static Item parseItem(String t) {
        String v = t.substring(2).replace("\\s", " ").replace("\\e", "");
        switch (t.charAt(0)) {
            case 'i': return new Int64Value(Long.parseLong(v));
            case 's': return new StringValue(v);
            case 'u': return StringValue.makeUntypedAtomic(net.sf.saxon.str.StringView.of(v));
            case 'b': return BooleanValue.get(Boolean.parseBoolean(v));
            case 'd': return new DoubleValue(v.equals("INF") ? Double.POSITIVE_INFINITY : Double.parseDouble(v));
            default: throw new IllegalArgumentException(t);
        }
    }

    // The bugs in the Java's subsequence() (SAXON-BUGS.md): calls that throw instead of
    // following GroundedValue's contract.
    static boolean knownSubsequenceBug(String impl, int size, int start, int length) {
        int s = Math.max(start, 0);
        switch (impl) {
            case "zeroOrMore": return s <= size && (length < 0 || (long) s + length > size);
            case "extent": return s <= size && length < 0;
            case "made": return size >= 2 && s <= size && length < 0;
            case "atomicArray": return s > size || length < 0 || (long) s + length > Integer.MAX_VALUE;
            default: return false;
        }
    }

    public static void main(String[] args) throws Exception {
        BooleanValue.TRUE.getItemType(); // registers the built-in types
        List<List<Item>> inputs = new ArrayList<>();
        for (String l : Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8)) {
            if (l.startsWith("#") || l.isEmpty()) {
                continue;
            }
            List<Item> list = new ArrayList<>();
            if (!l.equals("()")) {
                for (String t : l.split(" ")) {
                    list.add(parseItem(t));
                }
            }
            inputs.add(list);
        }
        for (int n = 0; n < inputs.size(); n++) {
            sequences("[" + n + "]", inputs.get(n));
        }
        memo();
        focus();
        others();
        ranges();
        codepoints();
        zeno();
        // UTF-8 whatever the platform's encoding, as the C# test reads it.
        java.io.PrintStream utf8 = new java.io.PrintStream(new java.io.FileOutputStream(java.io.FileDescriptor.out), true, StandardCharsets.UTF_8);
        utf8.print(out);
        utf8.flush();
    }

    static void sequences(String p, List<Item> list) {
        int size = list.size();
        List<AtomicValue> atomics = new ArrayList<>();
        for (Item i : list) {
            atomics.add((AtomicValue) i);
        }
        Map<String, GroundedValue> impls = new LinkedHashMap<>();
        impls.put("extent", new SequenceExtent.Of<>(list));
        impls.put("zeroOrMore", new ZeroOrMore<>(list));
        impls.put("zeno", ZenoSequence.fromList(list));
        impls.put("atomicArray", new AtomicArray(atomics));
        impls.put("made", SequenceExtent.makeSequenceExtent(list));
        if (size <= 1) {
            impls.put("zeroOrOne", new ZeroOrOne<>(size == 0 ? null : list.get(0)));
        }
        if (size == 1) {
            impls.put("one", new One<>(list.get(0)));
        }
        if (size >= 2) {
            GroundedValue a = new SequenceExtent.Of<>(list.subList(0, size / 2));
            GroundedValue b = new SequenceExtent.Of<>(list.subList(size / 2, size));
            impls.put("concat", a.concatenate(b));
        }
        int[][] subs = {{0, 0}, {0, 1}, {0, Integer.MAX_VALUE}, {1, Integer.MAX_VALUE}, {-1, 2}, {-5, Integer.MAX_VALUE},
                {1, 2}, {2, 1}, {size - 1, 1}, {size, 1}, {size + 1, 1}, {1, size}, {Integer.MIN_VALUE, Integer.MAX_VALUE},
                {0, -1}, {1, -1}, {size, 0}, {2, size}};
        GroundedValue end = new SequenceExtent.Of<Item>(List.of(new StringValue("end"), new Int64Value(99)));
        for (Map.Entry<String, GroundedValue> e : impls.entrySet()) {
            String q = p + " " + e.getKey();
            GroundedValue g = e.getValue();
            line(q + " length", g::getLength);
            line(q + " head", () -> item(g.head()));
            for (int i = -1; i <= size; i++) {
                int ii = i;
                line(q + " itemAt " + i, () -> item(g.itemAt(ii)));
            }
            line(q + " string", g::getStringValue);
            line(q + " unicode", () -> g.getUnicodeStringValue().toString());
            line(q + " ebv", g::effectiveBooleanValue);
            line(q + " reduce", () -> show(g.reduce()));
            line(q + " short", g::toShortString);
            line(q + " materialize", () -> show(g.materialize()));
            line(q + " items", () -> items(g.iterate()));
            line(q + " flags", () -> flags(g.iterate()));
            iterate(q, g.iterate(), size, true);
            for (int[] s : subs) {
                if (!knownSubsequenceBug(e.getKey(), size, s[0], s[1])) {
                    line(q + " sub " + s[0] + " " + s[1], () -> show(g.subsequence(s[0], s[1])));
                }
            }
            line(q + " concat", () -> show(g.concatenate(end)));
            line(q + " concat2", () -> show(g.concatenate(end, g)));
            line(q + " concat0", () -> show(g.concatenate()));
            line(q + " tool string", () -> SequenceTool.getStringValue(g).toString());
            line(q + " tool stringify", () -> SequenceTool.stringify(g));
            line(q + " tool length", () -> SequenceTool.getLength(g));
            for (int k = size - 1; k <= size + 1; k++) {
                int kk = k;
                line(q + " tool hasLength " + k, () -> SequenceTool.hasLength(g.iterate(), kk));
                line(q + " tool hasLength lazy " + k, () -> SequenceTool.hasLength(new ConcatenatingIterator(g.iterate(), EmptyIterator.INSTANCE), kk));
            }
            line(q + " tool sameLength", () -> SequenceTool.sameLength(g.iterate(), new ListIterator.Of<>(list)));
            line(q + " tool sameLength lazy", () -> SequenceTool.sameLength(new PrependIterator(new Int64Value(0), g.iterate()), new ListIterator.Of<>(list)));
            line(q + " tool asItem", () -> item(SequenceTool.asItem(g)));
            line(q + " tool asItem lazy", () -> item(SequenceTool.asItem(new LazySequence(g.iterate()))));
            line(q + " tool grounded", () -> show(SequenceTool.toGroundedValue(g.iterate())));
            line(q + " tool grounded lazy", () -> show(SequenceTool.toGroundedValue(new ConcatenatingIterator(g.iterate(), EmptyIterator.INSTANCE))));
            line(q + " tool itemAt 1", () -> item(SequenceTool.itemAt(g, 1)));
            line(q + " ebv iter", () -> ExpressionTool.effectiveBooleanValue(g.iterate()));
            line(q + " ebv head", () -> ExpressionTool.effectiveBooleanValue(g.head()));
            line(q + " atomizing", () -> items(new AtomizingIterator(g.iterate())));
            line(q + " untypedAtomizing", () -> items(new UntypedAtomizingIterator(g.iterate())));
            line(q + " lookahead", () -> {
                LookaheadIterator la = LookaheadIteratorImpl.makeLookaheadIterator(new ConcatenatingIterator(g.iterate(), EmptyIterator.INSTANCE));
                StringBuilder sb = new StringBuilder();
                while (la.hasNext()) {
                    sb.append(item(la.next())).append(';');
                }
                return sb.append(la.next() == null);
            });
        }
    }

    // Steps through an iterator, printing what it says at each step. Residues and the current
    // item are asked for only where the Java has no bug.
    static void iterate(String q, SequenceIterator it, int size, boolean residues) {
        StringBuilder sb = new StringBuilder();
        for (int k = 0; k <= size + 1; k++) {
            if (it instanceof LastPositionFinder lpf && lpf.supportsGetLength()) {
                sb.append("len=").append(lpf.getLength()).append(' ');
            }
            if (it instanceof LookaheadIterator la && la.supportsHasNext()) {
                sb.append("has=").append(la.hasNext()).append(' ');
            }
            if (residues && k <= size && it instanceof GroundedIterator gi && gi.isActuallyGrounded()) {
                sb.append("res=").append(show(gi.getResidue())).append(' ');
            }
            Item i = it.next();
            sb.append("next=").append(item(i)).append(' ');
            if (i != null && it instanceof FocusIterator fi) {
                sb.append("pos=").append(fi.position()).append(" cur=").append(item(fi.current())).append(' ');
            }
            sb.append("| ");
        }
        line(q + " steps", sb::toString);
        // The Java's DescendingRangeIterator reverses to an empty iterator (SAXON-BUGS.md).
        if (!(it instanceof net.sf.saxon.expr.DescendingRangeIterator)) {
            line(q + " steps reverse", () -> it instanceof ReversibleIterator ri ? items(ri.getReverseIterator()) : "-");
        }
    }

    static class Failing implements SequenceIterator {
        int n = 0;

        public Item next() {
            if (n++ == 2) {
                throw new UncheckedXPathException(new XPathException("boom", "FOER0000"));
            }
            return new Int64Value(n);
        }
    }

    static List<Item> ints(int from, int to) {
        List<Item> l = new ArrayList<>();
        for (int i = from; i <= to; i++) {
            l.add(new Int64Value(i));
        }
        return l;
    }

    static void memo() {
        for (int size : new int[]{0, 1, 2, 5, 60, 120}) {
            String q = "memo " + size;
            List<Item> list = ints(1, size);
            MemoSequence m = new MemoSequence(new ListIterator.Of<>(list));
            line(q + " itemAt 2", () -> item(m.itemAt(2)));
            SequenceIterator a = m.iterate();
            SequenceIterator b = m.iterate();
            line(q + " flags", () -> flags(a));
            line(q + " a1", () -> item(a.next()));
            line(q + " b1", () -> item(b.next()));
            line(q + " b2", () -> item(b.next()));
            line(q + " a residue", () -> show(((GroundedIterator) a).getResidue()));
            line(q + " a length", () -> ((LastPositionFinder) a).getLength());
            line(q + " a2", () -> item(a.next()));
            line(q + " a materialize", () -> show(((GroundedIterator) a).materialize()));
            line(q + " a rest", () -> items(a));
            line(q + " b rest", () -> items(b));
            line(q + " head", () -> item(m.head()));
            line(q + " again flags", () -> flags(m.iterate()));
            line(q + " again", () -> items(m.iterate()));
            line(q + " again steps", () -> {
                SequenceIterator c = m.iterate();
                StringBuilder sb = new StringBuilder();
                for (int k = 0; k < size; k++) {
                    if (c instanceof GroundedIterator gi) {
                        sb.append(show(gi.getResidue())).append(" / ");
                    }
                    sb.append(item(c.next())).append(" | ");
                }
                return sb;
            });
            for (int i : new int[]{-1, 0, size - 1, size, size + 5}) {
                line(q + " itemAt " + i, () -> item(m.itemAt(i)));
            }
            line(q + " materialize", () -> show(m.materialize()));
            line(q + " tool memo", () -> show(SequenceTool.toMemoSequence(new ListIterator.Of<>(list)).materialize()));
            line(q + " tool lazy", () -> show(SequenceTool.toLazySequence(new ListIterator.Of<>(list)).materialize()));
            line(q + " tool lazy kind", () -> SequenceTool.toLazySequence(new ConcatenatingIterator(new ListIterator.Of<>(list), EmptyIterator.INSTANCE)) instanceof LazySequence);
            line(q + " tool memo kind", () -> SequenceTool.toMemoSequence(new ConcatenatingIterator(new ListIterator.Of<>(list), EmptyIterator.INSTANCE)) instanceof MemoSequence);
            line(q + " unrepeatable", () -> SequenceTool.isUnrepeatable(m) + " " + SequenceTool.isUnrepeatable(new LazySequence(EmptyIterator.INSTANCE)));
        }
        MemoSequence e = new MemoSequence(EmptyIterator.INSTANCE);
        line("memo empty", () -> flags(e.iterate()) + " " + item(e.itemAt(0)) + " " + items(e.iterate()));
        MemoSequence f = new MemoSequence(new Failing());
        line("memo failing 1", () -> item(f.itemAt(1)));
        line("memo failing 2", () -> item(f.itemAt(2)));
        line("memo failing 3", () -> item(f.itemAt(1)));
        line("memo failing 4", () -> item(f.itemAt(3)));
        line("memo failing 5", () -> items(f.iterate()));
        MemoSequence g = new MemoSequence(new Failing());
        line("memo failing iter", () -> items(g.iterate()));
        line("memo failing iter again", () -> items(g.iterate()));
        LazySequence lazy = new LazySequence(new ListIterator.Of<>(ints(1, 3)));
        line("lazy head", () -> item(lazy.head()));
        line("lazy again", () -> items(lazy.iterate()));
        LazySequence lazy2 = new LazySequence(new ListIterator.Of<>(ints(1, 3)));
        line("lazy repeatable", () -> show((GroundedValue) lazy2.makeRepeatable()));
    }

    static void focus() {
        for (int size : new int[]{0, 1, 3, 6}) {
            for (int kind = 0; kind < 3; kind++) {
                List<Item> list = ints(1, size);
                SequenceIterator base = kind == 0 ? new ListIterator.Of<>(list)
                        : kind == 1 ? new ConcatenatingIterator(new ListIterator.Of<>(list.subList(0, size / 2)), new ListIterator.Of<>(list.subList(size / 2, size)))
                        : new ArrayIterator.Of<>(list.toArray(new Item[0]));
                FocusTrackingIterator f = FocusTrackingIterator.track(base);
                String q = "focus " + size + " " + kind;
                line(q + " flags", () -> f.supportsHasNext() + " " + f.isActuallyGrounded());
                StringBuilder sb = new StringBuilder();
                for (int k = 0; k <= size + 1; k++) {
                    if (k == size / 2) {
                        sb.append("last=").append(f.getLength()).append(' ');
                    }
                    if (f.supportsHasNext()) {
                        sb.append("has=").append(f.hasNext()).append(' ');
                    }
                    Item i = f.next();
                    sb.append(item(i)).append(" pos=").append(f.position()).append(" cur=").append(item(f.current())).append(" | ");
                }
                line(q + " steps", sb::toString);
                FocusIterator t = SequenceTool.focusTracker(new ListIterator.Of<>(list));
                line(q + " tracker", () -> (t instanceof FocusTrackingIterator) + " " + t.getLength());
                FocusTrackingIterator f2 = FocusTrackingIterator.track(new ListIterator.Of<>(list));
                line(q + " residue", () -> {
                    f2.next();
                    return show(f2.getResidue());
                });
                FocusTrackingIterator f3 = FocusTrackingIterator.track(new ListIterator.Of<>(list));
                line(q + " materialize", () -> show(f3.materialize()));
            }
        }
    }

    static void others() {
        Item one = new Int64Value(1);
        Item two = new StringValue("two");
        TwoItemIterator t = new TwoItemIterator(one, two);
        line("two flags", () -> flags(t));
        iterate("two", t, 2, true);
        line("two materialize", () -> show(new TwoItemIterator(one, two).materialize()));
        iterate("singleton", new SingletonIterator(one), 1, true);
        line("singleton flags", () -> flags(new SingletonIterator(one)));
        line("singleton make null", () -> flags(SingletonIterator.makeIterator(null)));
        line("singleton value", () -> item(new SingletonIterator(two).getValue()));
        iterate("singleAtomic", SingleAtomicIterator.makeIterator((AtomicValue) two), 1, true);
        line("singleAtomic flags", () -> flags(SingleAtomicIterator.makeIterator((AtomicValue) two)));
        iterate("empty", EmptyIterator.INSTANCE, 0, true);
        line("empty flags", () -> flags(EmptyIterator.INSTANCE) + " " + EmptyIterator.INSTANCE.nextAtomizedValue());
        iterate("emptyAtomic", EmptyAtomicIterator.INSTANCE, 0, true);
        line("emptyAtomic flags", () -> flags(EmptyAtomicIterator.INSTANCE));
        line("emptyAtomic materialize", () -> show(EmptyAtomicIterator.INSTANCE.materialize()));
        iterate("prepend", new PrependIterator(one, new ListIterator.Of<>(ints(5, 7))), 4, true);
        iterate("concat", new ConcatenatingIterator(new ListIterator.Of<>(ints(1, 2)), new ListIterator.Of<>(ints(3, 4))), 4, true);
        Item[] arr = ints(1, 6).toArray(new Item[0]);
        iterate("array", new ArrayIterator.Of<>(arr), 6, true);
        line("array flags", () -> flags(new ArrayIterator.Of<>(arr)));
        iterate("array slice", new ArrayIterator.Of<>(arr, 2, 5), 3, false);
        line("array slice materialize", () -> show(new ArrayIterator.Of<>(arr, 2, 5).materialize()));
        line("array slice reverse", () -> items(new ArrayIterator.Of<>(arr, 2, 5).getReverseIterator()));
        int[][] slices = {{1, 3}, {0, 2}, {2, Integer.MAX_VALUE}, {3, 2}, {1, 1}, {4, 9}, {-3, 2}};
        for (int[] s : slices) {
            line("array makeSlice " + s[0] + " " + s[1], () -> items(new ArrayIterator.Of<>(arr).makeSliceIterator(s[0], s[1])));
            line("array slice makeSlice " + s[0] + " " + s[1], () -> items(new ArrayIterator.Of<>(arr, 2, 5).makeSliceIterator(s[0], s[1])));
        }
        iterate("list", new ListIterator.Of<>(ints(1, 3)), 3, true);
        line("list materialize", () -> show(new ListIterator.Of<>(ints(1, 3)).materialize()));
        ManualIterator m1 = new ManualIterator(one);
        line("manual 1", () -> flags(m1) + " " + m1.getLength() + " " + m1.hasNext() + " " + item(m1.next()) + " " + item(m1.current()) + " " + m1.position());
        line("manual 1 reverse", () -> {
            ManualIterator r = m1.getReverseIterator();
            return item(r.current()) + " " + r.position() + " " + show(r.materialize()) + " " + show(r.getResidue());
        });
        ManualIterator m2 = new ManualIterator(two, 3);
        line("manual 2", () -> item(m2.current()) + " " + m2.position());
        line("manual 2 length", m2::getLength);
        m2.setLengthFinder(() -> 5);
        m2.incrementPosition();
        line("manual 2 after", () -> m2.getLength() + " " + m2.position() + " " + m2.hasNext());
        m2.setPosition(5);
        m2.setContextItem(one);
        line("manual 2 end", () -> m2.position() + " " + m2.hasNext() + " " + item(m2.current()));
        ManualIterator m3 = new ManualIterator();
        line("manual 3", () -> item(m3.current()) + " " + m3.position());
        GroundedValue z = new ZeroOrOne<>(null);
        line("zeroOrOne empty", () -> show(z) + " " + z.getLength() + " " + z.effectiveBooleanValue() + " [" + z.getStringValue() + "] " + z);
        line("zeroOrOne toString", () -> new ZeroOrOne<>(two).toString());
        line("zeroOrMore toString", () -> new ZeroOrMore<>(ints(1, 3)) + " " + new ZeroOrMore<>(new ArrayList<Item>()));
        line("extent toString", () -> new SequenceExtent.Of<>(ints(1, 3)) + " " + new SequenceExtent.Of<>(new ArrayList<Item>()));
        line("extent sub-extent", () -> show(new SequenceExtent.Of<>(new SequenceExtent.Of<>(ints(1, 6)), 2, 3)));
        line("extent reverse", () -> items(new SequenceExtent.Of<>(ints(1, 4)).reverseIterate()));
        line("zeroOrMore reverse", () -> items(new ZeroOrMore<>(ints(1, 4)).reverseIterate()));
        line("zeroOrMore from", () -> show(ZeroOrMore.fromSequenceIterator(new ListIterator.Of<>(ints(1, 3)))));
        line("oneOrMore", () -> show(OneOrMore.makeOneOrMore(new SequenceExtent.Of<>(ints(1, 3)))));
        line("oneOrMore empty", () -> show(OneOrMore.makeOneOrMore(EmptySequence.getInstance())));
        line("one", () -> show(One.bool(true)) + " " + show(One.string("a")) + " " + show(One.integer(-3)) + " " + show(One.dbl(0.5)));
        line("atomicArray iter", () -> show(new AtomicArray(new ListIterator.Of<>(ints(1, 3)))));
        line("itemOrEmpty", () -> show(SequenceTool.itemOrEmpty(null)) + " " + show(SequenceTool.itemOrEmpty(one)));
        line("wrapper", () -> items(new IteratorWrapper(ints(1, 3).iterator())));
        line("ebv function-free errors", () -> ExpressionTool.effectiveBooleanValue(new ListIterator.Of<>(List.of(new DateValue(2024, (byte) 1, (byte) 1)))));
        line("ebv date item", () -> ExpressionTool.effectiveBooleanValue(new DateValue(2024, (byte) 1, (byte) 1)));
        line("ebv two strings", () -> ExpressionTool.effectiveBooleanValue(new ListIterator.Of<>(List.of(new StringValue("a"), new StringValue("b")))));
        line("ebv two numbers", () -> ExpressionTool.effectiveBooleanValue(new ListIterator.Of<>(List.of(new DoubleValue(1), new StringValue("b")))));
        line("ebv two booleans", () -> ExpressionTool.effectiveBooleanValue(new ListIterator.Of<>(List.of(BooleanValue.TRUE, BooleanValue.TRUE))));
        line("ebv null", () -> ExpressionTool.effectiveBooleanValue((Item) null));
        line("ebv decimal", () -> ExpressionTool.effectiveBooleanValue(new BigDecimalValue(new BigDecimal("0.0"))) + " " + ExpressionTool.effectiveBooleanValue(new BigDecimalValue(new BigDecimal("0.5"))));
    }

    static void ranges() {
        long[][] specs = {{1, 1, 5}, {5, -1, 1}, {3, 1, 3}, {-2, 1, 2}, {0, -1, -4}, {7, 1, 8}};
        for (long[] s : specs) {
            IntegerRange r = new IntegerRange(s[0], s[1], s[2]);
            String q = "range " + s[0] + " " + s[1] + " " + s[2];
            int size = r.getLength();
            line(q + " basics", () -> r + " " + r.getStart() + " " + r.getStep() + " " + r.getEnd() + " " + size + " " + item(r.head()));
            line(q + " string", r::getStringValue);
            line(q + " ebv", r::effectiveBooleanValue);
            line(q + " reduce", () -> show(r.reduce()));
            line(q + " items", () -> items(r.iterate()));
            if (s[1] > 0) {
                // The Java's Iterable ignores a negative step (SAXON-BUGS.md).
                line(q + " iterable", () -> {
                    StringBuilder sb = new StringBuilder();
                    for (AtomicValue v : r) {
                        sb.append(v).append(' ');
                    }
                    return sb;
                });
            }
            for (int i = -1; i <= size; i++) {
                int ii = i;
                line(q + " itemAt " + i, () -> item(r.itemAt(ii)));
            }
            line(q + " flags", () -> flags(r.iterate()));
            iterate(q, r.iterate(), size, false);
            line(q + " materialize", () -> ((GroundedIterator) r.iterate()).materialize().toString());
            if (s[1] > 0) {
                // The Java's subsequence() ignores the step, and fails for a negative one (SAXON-BUGS.md).
                int[][] subs = {{0, 1}, {1, 2}, {0, Integer.MAX_VALUE}, {2, Integer.MAX_VALUE}, {-1, 2}, {size, 1}, {0, 0}, {1, -1}};
                for (int[] sub : subs) {
                    line(q + " sub " + sub[0] + " " + sub[1], () -> {
                        GroundedValue v = r.subsequence(sub[0], sub[1]);
                        return v.getClass().getSimpleName() + " " + show(v);
                    });
                }
            }
            for (NumericValue n : new NumericValue[]{new Int64Value(3), new Int64Value(9), new DoubleValue(2.0), new DoubleValue(2.5), new BigDecimalValue(new BigDecimal("-2.0")), new FloatValue(1e30f)}) {
                line(q + " containsEq " + n, () -> ((net.sf.saxon.tree.iter.RangeIterator) r.iterate()).containsEq(n));
            }
        }
        line("range bad step", () -> new IntegerRange(1, 0, 5));
        line("range bad end", () -> new IntegerRange(5, 1, 1));
        line("range too long", () -> new IntegerRange(0, 1, 1L << 40));
        IntegerValue big = IntegerValue.makeIntegerValue(BigInteger.valueOf(Long.MAX_VALUE).add(BigInteger.ONE));
        IntegerValue big3 = IntegerValue.makeIntegerValue(BigInteger.valueOf(Long.MAX_VALUE).add(BigInteger.valueOf(4)));
        IntegerValue[][] makes = {{new Int64Value(1), new Int64Value(5)}, {new Int64Value(5), new Int64Value(1)}, {new Int64Value(2), new Int64Value(2)},
                {big, big3}, {new Int64Value(Long.MAX_VALUE - 1), big}, {big3, big}, {new Int64Value(1), new Int64Value(1L << 40)}, {null, new Int64Value(1)}};
        for (IntegerValue[] mk : makes) {
            String q = "make " + mk[0] + " " + mk[1];
            line(q, () -> {
                AtomicIterator it = AscendingRangeIterator.makeRangeIterator(mk[0], Int64Value.PLUS_ONE, mk[1]);
                return it.getClass().getSimpleName() + " " + flags(it);
            });
            line(q + " steps", () -> {
                AtomicIterator it = AscendingRangeIterator.makeRangeIterator(mk[0], Int64Value.PLUS_ONE, mk[1]);
                iterate(q, it, 6, false);
                return "";
            });
            line(q + " range", () -> {
                net.sf.saxon.tree.iter.RangeIterator it = (net.sf.saxon.tree.iter.RangeIterator) AscendingRangeIterator.makeRangeIterator(mk[0], Int64Value.PLUS_ONE, mk[1]);
                return it.getFirst() + " " + it.getLast() + " " + it.getMin() + " " + it.getMax() + " " + it.getStep() + " " + it.containsEq(new Int64Value(3)) + " " + it.containsEq(big);
            });
        }
        line("make step 0", () -> items(AscendingRangeIterator.makeRangeIterator(new Int64Value(1), Int64Value.ZERO, new Int64Value(5))));
    }

    static void codepoints() {
        String[] strings = {"", "abc", "\u00e9\uD83D\uDE00x", "\uD83D\uDE00\uD83D\uDE01"};
        for (int i = 0; i < strings.length; i++) {
            String s = strings[i];
            line("codepoints " + i, () -> items(new StringValue(s).iterateCharacters()));
        }
    }

    static void zeno() {
        ZenoChain<Integer> chain = new ZenoChain<>();
        ZenoChain<Integer> other = new ZenoChain<Integer>().addAll(List.of(900, 901, 902));
        int counter = 0;
        for (int step = 0; step < 600; step++) {
            int size = chain.size();
            int op = next(10);
            String desc;
            try {
                switch (op) {
                    case 0: case 1: case 2:
                        desc = "add";
                        chain = chain.add(counter++);
                        break;
                    case 3:
                        desc = "prepend";
                        chain = chain.prepend(counter++);
                        break;
                    case 4: {
                        int n = next(size + 1);
                        desc = "insert " + n;
                        chain = chain.insert(n, counter++);
                        break;
                    }
                    case 5: {
                        int n = size == 0 ? 0 : next(size);
                        desc = "remove " + n;
                        chain = chain.remove(n);
                        break;
                    }
                    case 6: {
                        int n = size == 0 ? 0 : next(size);
                        desc = "replace " + n;
                        chain = chain.replace(n, counter++);
                        break;
                    }
                    case 7: {
                        int a = next(size + 1);
                        int b = a + next(size - a + 1);
                        desc = "subList " + a + " " + b;
                        if (b - a < 3 && size > 40) {
                            desc += " (kept)";
                            chain.subList(a, b);
                        } else {
                            chain = chain.subList(a, b);
                        }
                        break;
                    }
                    case 8:
                        desc = "concat";
                        chain = chain.concat(other);
                        other = other.add(counter++);
                        break;
                    default:
                        desc = "concat self";
                        if (size < 300) {
                            chain = chain.concat(chain);
                        }
                        break;
                }
            } catch (IndexOutOfBoundsException e) {
                desc = "!index";
            }
            ZenoChain<Integer> c = chain;
            String d = desc;
            line("zeno " + step + " " + d, () -> c.size() + " " + c.isEmpty() + " " + c.isSingleton() + " " + (c.isEmpty() ? "" : c.showMetrics()));
            if (step % 25 == 0) {
                line("zeno " + step + " items", c::toString);
                line("zeno " + step + " get", () -> {
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < c.size(); i += 7) {
                        sb.append(c.get(i)).append(' ');
                    }
                    return sb;
                });
            }
        }
        ZenoChain<Integer> c = chain;
        line("zeno get -1", () -> c.get(-1));
        line("zeno get size", () -> c.get(c.size()));
        line("zeno subList bad", () -> c.subList(3, 1));
        line("zeno remove bad", () -> c.remove(c.size()));
        line("zeno insert bad", () -> c.insert(c.size() + 1, 0));
        line("zeno empty metrics", () -> new ZenoChain<Integer>().showMetrics());
        List<Item> l = ints(1, 40);
        ZenoSequence zs = ZenoSequence.fromList(l);
        line("zenoseq append", () -> show(zs.append(new StringValue("x")).subsequence(38, 5)));
        line("zenoseq appendSequence", () -> show(new ZenoSequence().appendSequence(zs).subsequence(0, 2)) + " " + show(zs.appendSequence(EmptySequence.getInstance()).subsequence(39, 9))
                + " " + show(zs.appendSequence(new Int64Value(77)).subsequence(39, 9)) + " " + show(zs.appendSequence(zs).subsequence(38, 4))
                + " " + show(zs.appendSequence(new SequenceExtent.Of<>(ints(5, 6))).subsequence(39, 9)));
        line("zenoseq join", () -> show(ZenoSequence.join(List.of(zs.subsequence(0, 2), new Int64Value(0), EmptySequence.getInstance(), ZenoSequence.fromList(ints(7, 8))))));
        line("zenoseq fromGrounded", () -> show(ZenoSequence.fromGroundedValue(new SequenceExtent.Of<>(ints(1, 3)))) + " " + (ZenoSequence.fromGroundedValue(zs) == zs));
        line("zenoseq sub", () -> show(zs.subsequence(5, 3)) + " " + show(zs.subsequence(5, 1)) + " " + show(zs.subsequence(1, 39)));
    }
}
