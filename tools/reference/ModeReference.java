// New in the port: not a port of a Saxon file. It builds XSLT modes and template rules with
// Saxon-HE's own Java classes (net.sf.saxon.trans.SimpleMode, expr.instruct.TemplateRule,
// ApplyTemplates, CallTemplate, NextMatch, ApplyImports, LocalParam, WithParam) from the test
// cases in tests/Saxon.Tests/Trans/ModeReference.inputs.txt, applies templates, and prints what
// each "apply" line produces. tests/Saxon.Tests/Trans/ModeReferenceTests.cs does the same on the
// C# port and checks it answers the same. CI's Java job runs this and fails if the committed
// ModeReference.expected.txt differs from what the Java says.
//
// The stylesheet compiler isn't ported yet, so this builds what it would build, by hand. The
// input lines, with fields separated by tabs:
//   test  NAME                         start a new test: no modes, no templates
//   doc   XML                          the source document
//   mode  NAME  PROP=VALUE ...         xsl:mode properties (NAME "#unnamed" is the unnamed mode)
//   rule  MODE  PREC  MIN  PRIO  PATTERN  BODY   a template rule (PRIO "NaN" for the default)
//   named NAME  BODY                   a named template
//   apply MODE  SELECT                 apply templates to SELECT (evaluated with the document as
//                                      context item); prints the result, or "!" and the error
// A BODY is instructions separated by " ;; ", each with fields separated by "~":
//   xp~EXPR                  an XPath expression
//   at~MODE~SELECT~PARAMS    xsl:apply-templates (MODE "#current" or "#unnamed")
//   nm~PARAMS                xsl:next-match
//   ai~PARAMS                xsl:apply-imports
//   ct~NAME~PARAMS           xsl:call-template
//   param~NAME~FLAGS~DEFAULT xsl:param (FLAGS: t tunnel, r required, - none; DEFAULT "-" for none)
// PARAMS are "name=EXPR" fields (a tunnel parameter is "^name=EXPR"). Variables $p, $q, $r and
// $t are declared, and a parameter of one of those names uses that variable's slot.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ModeReference.java \
//       tests/Saxon.Tests/Trans/ModeReference.inputs.txt > tests/Saxon.Tests/Trans/ModeReference.expected.txt
//
// Keep it in step with ModeReferenceTests.cs: same static context, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.Controller;
import net.sf.saxon.event.ComplexContentOutputter;
import net.sf.saxon.event.SequenceCollector;
import net.sf.saxon.expr.Component;
import net.sf.saxon.expr.Expression;
import net.sf.saxon.expr.XPathContextMajor;
import net.sf.saxon.expr.instruct.*;
import net.sf.saxon.expr.parser.ContextItemStaticInfo;
import net.sf.saxon.expr.parser.ExpressionVisitor;
import net.sf.saxon.expr.parser.Loc;
import net.sf.saxon.expr.parser.Optionality;
import net.sf.saxon.om.*;
import net.sf.saxon.pattern.Pattern;
import net.sf.saxon.pattern.nodetest.AnyGNode;
import net.sf.saxon.sxpath.IndependentContext;
import net.sf.saxon.sxpath.XPathEvaluator;
import net.sf.saxon.trans.Mode;
import net.sf.saxon.trans.SimpleMode;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.Visibility;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.trans.rules.Rule;
import net.sf.saxon.tree.iter.ManualIterator;
import net.sf.saxon.type.AnyItemType;
import net.sf.saxon.type.Type;
import net.sf.saxon.value.SequenceType;

import javax.xml.transform.stream.StreamSource;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.PrintStream;
import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.*;

public class ModeReference {

    static final Configuration config = new Configuration();
    static final String[] VARS = {"p", "q", "r", "t"};

    static IndependentContext env;
    static XPathEvaluator evaluator;
    static Map<String, SimpleMode> modes;
    static Map<String, NamedTemplate> named;
    static List<String[]> pendingNamed;
    static NodeInfo doc;
    static boolean finished;
    static int sequence;

    static String esc(String s) {
        return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t");
    }

    static String err(XPathException e) {
        return "!" + (e.getErrorCodeQName() == null ? "" : e.getErrorCodeQName().getLocalPart()) + " " + e.getMessage();
    }

    static void newTest() {
        env = new IndependentContext(config);
        for (String v : VARS) {
            env.declareVariable(NamespaceUri.NULL, v);
        }
        evaluator = new XPathEvaluator(config);
        evaluator.setStaticContext(env);
        modes = new LinkedHashMap<>();
        named = new LinkedHashMap<>();
        pendingNamed = new ArrayList<>();
        finished = false;
        sequence = 0;
    }

    static StructuredQName qn(String name) {
        return new StructuredQName("", NamespaceUri.NULL, name);
    }

    static SimpleMode mode(String name) {
        SimpleMode m = modes.get(name);
        if (m == null) {
            m = new SimpleMode(name.equals("#unnamed") ? Mode.UNNAMED_MODE_NAME : qn(name));
            Component c = m.makeDeclaringComponent(Visibility.PRIVATE, null);
            modes.put(name, m);
        }
        return m;
    }

    static NamedTemplate namedTemplate(String name) {
        NamedTemplate t = named.get(name);
        if (t == null) {
            t = new NamedTemplate(qn(name), config);
            t.makeDeclaringComponent(Visibility.PRIVATE, null);
            named.put(name, t);
        }
        return t;
    }

    static Expression xpath(String text) throws XPathException {
        return evaluator.createExpression(text).getInternalExpression();
    }

    static int slotOf(String name) {
        for (int i = 0; i < VARS.length; i++) {
            if (VARS[i].equals(name)) {
                return i;
            }
        }
        throw new IllegalArgumentException("Unknown variable " + name);
    }

    // Parameters from the "name=EXPR" fields from index 'from'; tunnel ones go in 'tunnel'.
    static void params(Expression parent, String[] f, int from, List<WithParam> normal, List<WithParam> tunnel)
            throws XPathException {
        for (int i = from; i < f.length; i++) {
            String s = f[i];
            boolean isTunnel = s.startsWith("^");
            if (isTunnel) {
                s = s.substring(1);
            }
            int eq = s.indexOf('=');
            WithParam wp = new WithParam();
            wp.setVariableQName(qn(s.substring(0, eq)));
            wp.setRequiredType(SequenceType.ANY_SEQUENCE);
            wp.setSelectExpression(parent, xpath(s.substring(eq + 1)));
            (isTunnel ? tunnel : normal).add(wp);
        }
    }

    static Expression instruction(String text) throws XPathException {
        String[] f = text.split("~", -1);
        switch (f[0]) {
            case "xp":
                return xpath(f[1]);
            case "at": {
                boolean current = f[1].equals("#current");
                ApplyTemplates at = new ApplyTemplates(xpath(f[2]), current, false, false, false,
                        current ? null : mode(f[1]), null);
                List<WithParam> normal = new ArrayList<>();
                List<WithParam> tunnel = new ArrayList<>();
                params(at, f, 3, normal, tunnel);
                at.setActualParams(normal.toArray(new WithParam[0]));
                at.setTunnelParams(tunnel.toArray(new WithParam[0]));
                return at;
            }
            case "nm":
            case "ai": {
                ApplyNextMatchingTemplate inst = f[0].equals("nm") ? new NextMatch(false) : new ApplyImports();
                List<WithParam> normal = new ArrayList<>();
                List<WithParam> tunnel = new ArrayList<>();
                params(inst, f, 1, normal, tunnel);
                inst.setActualParams(normal.toArray(new WithParam[0]));
                inst.setTunnelParams(tunnel.toArray(new WithParam[0]));
                return inst;
            }
            case "ct": {
                CallTemplate ct = new CallTemplate(namedTemplate(f[1]), qn(f[1]), false, false);
                List<WithParam> normal = new ArrayList<>();
                List<WithParam> tunnel = new ArrayList<>();
                params(ct, f, 2, normal, tunnel);
                ct.setActualParameters(normal.toArray(new WithParam[0]), tunnel.toArray(new WithParam[0]));
                return ct;
            }
            case "param": {
                LocalParam lp = new LocalParam();
                lp.setVariableQName(qn(f[1]));
                lp.setSlotNumber(slotOf(f[1]));
                lp.setRequiredType(SequenceType.ANY_SEQUENCE);
                lp.setTunnel(f[2].contains("t"));
                lp.setRequiredParam(f[2].contains("r"));
                if (!f[3].equals("-")) {
                    lp.setSelectExpression(xpath(f[3]));
                }
                return lp;
            }
            default:
                throw new IllegalArgumentException("Unknown instruction " + f[0]);
        }
    }

    static Expression body(String text) throws XPathException {
        List<Expression> list = new ArrayList<>();
        for (String s : text.split(" ;; ")) {
            list.add(instruction(s));
        }
        return list.size() == 1 ? list.get(0) : new Block(list.toArray(new Expression[0]));
    }

    static Pattern pattern(String text) throws XPathException {
        Pattern pat = Pattern.make(text, env, null);
        ExpressionVisitor visitor = ExpressionVisitor.make(env);
        ContextItemStaticInfo cisi = config.makeContextItemStaticInfo(AnyItemType.getInstance(), Optionality.OPTIONAL);
        pat = pat.typeCheck(visitor, cisi);
        return pat.optimize(visitor, cisi);
    }

    static void finish() throws XPathException {
        if (finished) {
            return;
        }
        finished = true;
        SlotManager frame = env.getStackFrameMap();
        for (NamedTemplate t : named.values()) {
            t.setStackFrameMap(frame);
        }
        for (SimpleMode m : modes.values()) {
            m.resolveProperties(null);
            m.computeRankings(0);
            m.allocateAllPatternSlots();
        }
    }

    // A node or atomic value, written out so the two sides can compare it.
    static void show(Item item, StringBuilder sb) {
        if (!(item instanceof NodeInfo node)) {
            sb.append('\'').append(item.getStringValue()).append('\'');
            return;
        }
        switch (node.getNodeKind()) {
            case Type.DOCUMENT -> {
                sb.append("#doc[");
                children(node, sb);
                sb.append(']');
            }
            case Type.ELEMENT -> {
                sb.append('<').append(node.getDisplayName());
                SequenceIterator atts = node.iterateAttributeAxis(AnyGNode.TEST);
                for (Item a; (a = atts.next()) != null; ) {
                    sb.append(' ').append(((NodeInfo) a).getDisplayName()).append("=\"").append(a.getStringValue()).append('"');
                }
                sb.append('>');
                children(node, sb);
                sb.append("</").append(node.getDisplayName()).append('>');
            }
            case Type.ATTRIBUTE ->
                    sb.append('@').append(node.getDisplayName()).append("=\"").append(node.getStringValue()).append('"');
            case Type.TEXT -> sb.append('"').append(node.getStringValue()).append('"');
            case Type.COMMENT -> sb.append("<!--").append(node.getStringValue()).append("-->");
            case Type.PROCESSING_INSTRUCTION ->
                    sb.append("<?").append(node.getLocalPart()).append(' ').append(node.getStringValue()).append("?>");
            case Type.NAMESPACE -> sb.append("ns:").append(node.getLocalPart()).append('=').append(node.getStringValue());
            default -> sb.append("?");
        }
    }

    static void children(NodeInfo node, StringBuilder sb) {
        SequenceIterator kids = node.iterateChildAxis(AnyGNode.TEST);
        for (Item k; (k = kids.next()) != null; ) {
            show(k, sb);
        }
    }

    static String apply(String modeName, String select) throws XPathException {
        finish();
        SimpleMode m = mode(modeName);
        Controller controller = new Controller(config);
        XPathContextMajor context = controller.newXPathContext();
        context.openStackFrame(env.getStackFrameMap());
        context.setCurrentIterator(new ManualIterator(doc));
        SequenceIterator iter = xpath(select).iterate(context);
        SequenceCollector seq = controller.allocateSequenceOutputter();
        ComplexContentOutputter out = new ComplexContentOutputter(seq);
        out.open();
        XPathContextMajor c2 = context.newContext();
        c2.trackFocus(iter);
        c2.setCurrentMode((Component.M) m.getDeclaringComponent());
        c2.setCurrentComponent(m.getDeclaringComponent());
        m.applyTemplates(null, null, null, out, c2, Loc.NONE);
        out.close();
        StringBuilder sb = new StringBuilder();
        boolean first = true;
        for (Item item : seq.getList()) {
            sb.append(first ? "" : ", ");
            show(item, sb);
            first = false;
        }
        return sb.toString();
    }

    public static void main(String[] args) throws Exception {
        List<String> lines = Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8);
        StringBuilder out = new StringBuilder();
        newTest();
        for (String line : lines) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            String[] f = line.split("\t", -1);
            String result = null;
            try {
                switch (f[0]) {
                    case "test" -> newTest();
                    case "doc" -> doc = config.buildDocumentTree(new StreamSource(new StringReader(f[1]))).getRootNode();
                    case "mode" -> {
                        SimpleMode m = mode(f[1]);
                        for (int i = 2; i < f.length; i++) {
                            int eq = f[i].indexOf('=');
                            m.setExplicitProperty(f[i].substring(0, eq), f[i].substring(eq + 1), 0);
                        }
                    }
                    case "rule" -> {
                        SimpleMode m = mode(f[1]);
                        TemplateRule tr = new TemplateRule();
                        Pattern pat = pattern(f[5]);
                        tr.setMatchPattern(pat);
                        tr.setBody(body(f[6]));
                        tr.setStackFrameMap(env.getStackFrameMap());
                        double prio = f[4].equals("NaN") ? pat.getDefaultPriority() : Double.parseDouble(f[4]);
                        m.setHasRules(true);
                        Rule r = m.makeRule(pat, tr, Integer.parseInt(f[2]), Integer.parseInt(f[3]), prio, sequence++, 0);
                        m.addRule(pat, r);
                    }
                    case "named" -> namedTemplate(f[1]).setBody(body(f[2]));
                    case "apply" -> result = apply(f[1], f[2]);
                    default -> throw new IllegalArgumentException(f[0]);
                }
            } catch (XPathException e) {
                result = err(e);
            } catch (UncheckedXPathException e) {
                result = err(e.getXPathException());
            }
            out.append(esc(line));
            if (result != null) {
                out.append('\t').append(esc(result));
            }
            out.append('\n');
        }
        PrintStream ps = new PrintStream(new FileOutputStream(FileDescriptor.out), true, StandardCharsets.UTF_8);
        ps.print(out);
        ps.flush();
    }
}
