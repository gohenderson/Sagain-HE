// New in the port: not a port of a Saxon file. It makes the SEF files (compiled stylesheets)
// that tests/Saxon.Tests/Trans/SefReferenceTests.cs loads with the port, and says what Saxon-HE's
// Java does with each one.
//
// Saxon-HE can load a SEF file but can't write one: StylesheetPackage.export and
// Configuration.newExpressionExporter need Saxon-EE. Everything below the package level can be
// exported in Saxon-HE, though (the components, keys, accumulators, output properties, character
// maps, space stripping rules and decimal formats each have an export method), so this writes the
// package element itself, as PackageLoaderHE reads it, and lets Saxon-HE's own code write the
// rest, with the checksum Saxon-HE checks on loading. One gap is filled in here: Saxon-HE's
// Mode.exportUseAccumulators writes nothing (Saxon-EE's does), so the mode's useAcc attribute is
// added where that method would put it.
//
// The inputs (tests/Saxon.Tests/Trans/SefReference.inputs.txt) are described at the top of that
// file. For each stylesheet this compiles it (base URI file:/sef/NAME.xsl), writes OUTDIR/NAME.sef,
// loads that file with XsltCompiler.loadExecutablePackage, runs it on the current source document
// (or from xsl:initial-template), and prints "NAME<TAB>RESULT", the serialized result with \, tab
// and newlines escaped, or "!CODE message" for an error. When running the source stylesheet
// itself gives something else, it also prints "NAME<TAB>#source: RESULT".
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/SefReference.java \
//       tests/Saxon.Tests/Trans/SefReference.inputs.txt tests/Saxon.Tests/Trans/SefReference \
//       > tests/Saxon.Tests/Trans/SefReference.expected.txt
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.PreparedStylesheet;
import net.sf.saxon.expr.Component;
import net.sf.saxon.expr.Expression;
import net.sf.saxon.expr.Operand;
import net.sf.saxon.expr.instruct.Actor;
import net.sf.saxon.expr.instruct.TemplateRule;
import net.sf.saxon.expr.instruct.UserFunction;
import net.sf.saxon.functions.hof.UserFunctionReference;
import net.sf.saxon.trans.SimpleMode;
import net.sf.saxon.expr.accum.Accumulator;
import net.sf.saxon.om.NamespaceUri;
import net.sf.saxon.om.SpaceStrippingRule;
import net.sf.saxon.om.StructuredQName;
import net.sf.saxon.s9api.*;
import net.sf.saxon.serialize.CharacterMap;
import net.sf.saxon.style.StylesheetPackage;
import net.sf.saxon.trace.ExpressionPresenter;
import net.sf.saxon.trans.DecimalFormatManager;
import net.sf.saxon.trans.Mode;

import javax.xml.transform.stream.StreamResult;
import javax.xml.transform.stream.StreamSource;
import java.io.File;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.PrintStream;
import java.io.StringWriter;
import java.io.StringReader;
import java.lang.reflect.Field;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Properties;
import java.util.TreeMap;
import java.util.TreeSet;
import net.sf.saxon.trans.XPathException;

public class SefReference {

    public static void main(String[] args) throws Exception {
        PrintStream out = new PrintStream(new FileOutputStream(FileDescriptor.out), true, "UTF-8");
        File outDir = new File(args[1]);
        outDir.mkdirs();
        String doc = null;
        for (String line : Files.readAllLines(Paths.get(args[0]), StandardCharsets.UTF_8)) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            String[] f = line.split("\t", 3);
            if (f[0].equals("doc")) {
                doc = f[1].equals("-") ? null : f[1];
                continue;
            }
            String name = f[1];
            String xsl = f[2];
            File sef = new File(outDir, name + ".sef");
            Processor processor = new Processor(false);
            XsltCompiler compiler = processor.newXsltCompiler();
            XsltExecutable source = compiler.compile(new StreamSource(new StringReader(xsl), "file:/sef/" + name + ".xsl"));
            PreparedStylesheet ps = source.getUnderlyingCompiledStylesheet();
            write(processor.getUnderlyingConfiguration(), ps.getTopLevelPackage(), sef);

            String fromSef;
            try {
                fromSef = run(processor, processor.newXsltCompiler().loadExecutablePackage(sef.toURI()), doc);
            } catch (SaxonApiException e) {
                fromSef = "!load " + error(e);
            } catch (RuntimeException e) {
                fromSef = "!load " + e.getClass().getSimpleName() + " " + esc(String.valueOf(e.getMessage()));
            }
            String fromSource = run(processor, source, doc);
            out.println(name + "\t" + fromSef);
            if (!fromSource.equals(fromSef)) {
                out.println(name + "\t#source: " + fromSource);
            }
        }
    }

    static String run(Processor processor, XsltExecutable exec, String doc) {
        try {
            Xslt30Transformer t = exec.load30();
            t.setMessageHandler(m -> {});
            StringWriter sw = new StringWriter();
            Serializer ser = t.newSerializer(sw);
            if (doc == null) {
                t.callTemplate(null, ser);
            } else {
                XdmNode node = processor.newDocumentBuilder().build(
                        new StreamSource(new StringReader(doc), "file:/sef/in.xml"));
                t.setGlobalContextItem(node);
                t.applyTemplates(node, ser);
            }
            return esc(sw.toString());
        } catch (SaxonApiException e) {
            return error(e);
        }
    }

    static String error(SaxonApiException e) {
        QName code = e.getErrorCode();
        return "!" + (code == null ? "" : code.getLocalName()) + " " + esc(e.getMessage());
    }

    static String esc(String s) {
        return s.replace("\\", "\\\\").replace("\t", "\\t").replace("\r", "\\r").replace("\n", "\\n");
    }

    @SuppressWarnings("unchecked")
    static <T> T field(Object o, String name) throws Exception {
        Class<?> c = o.getClass();
        while (c != null) {
            try {
                Field f = c.getDeclaredField(name);
                f.setAccessible(true);
                return (T) f.get(o);
            } catch (NoSuchFieldException e) {
                c = c.getSuperclass();
            }
        }
        throw new NoSuchFieldException(name);
    }

    static void write(Configuration config, StylesheetPackage pack, File file) throws Exception {
        // Saxon-HE's Mode.exportUseAccumulators is an empty hook (Saxon-EE fills it in), so
        // the presenter writes the mode's useAcc attribute itself, just before patternSlots,
        // where the hook would put it.
        Mode[] currentMode = new Mode[1];
        ExpressionPresenter out = new ExpressionPresenter() {
            @Override
            public void emitAttribute(String name, String value) {
                if (name.equals("patternSlots") && currentMode[0] != null) {
                    Mode mode = currentMode[0];
                    currentMode[0] = null;
                    TreeSet<String> names = new TreeSet<>();
                    for (Accumulator a : mode.getAccumulators()) {
                        names.add(a.getAccumulatorName().getEQName());
                    }
                    if (!names.isEmpty()) {
                        super.emitAttribute("useAcc", String.join(" ", names));
                    }
                }
                super.emitAttribute(name, value);
            }
        };
        out.init(config, new StreamResult(file), true);
        out.setDefaultNamespace(NamespaceUri.SAXON_XSLT_EXPORT);
        out.getOptions().target = "HE";
        out.getOptions().targetVersion = 1;
        out.getOptions().rootPackage = pack;

        out.startElement("package");
        out.emitAttribute("version", pack.getHostLanguageVersion() >= 40 ? "40" : "30");
        out.emitAttribute("packageVersion", pack.getPackageVersion().toString());
        out.emitAttribute("saxonVersion", "13.1");
        out.emitAttribute("target", "HE");
        out.emitAttribute("targetVersion", "1");
        if (pack.getPackageName() != null) {
            out.emitAttribute("name", pack.getPackageName());
        }
        out.emitAttribute("id", "0");
        out.emitAttribute("relocatable", "false");
        out.emitAttribute("implicit", pack.isImplicitPackage() ? "true" : "false");
        if (pack.isDeclaredModes()) {
            out.emitAttribute("declaredModes", "1");
        }
        StructuredQName defaultMode = pack.getDefaultMode();
        if (defaultMode != null && !defaultMode.equals(Mode.UNNAMED_MODE_NAME)) {
            out.emitAttribute("defaultMode", defaultMode);
        }

        if (pack.getContextItemRequirements() != null) {
            pack.getContextItemRequirements().export(out);
        }

        Map<Component, Integer> componentIdMap = new HashMap<>();
        Map<StylesheetPackage, Integer> packageIdMap = new HashMap<>();
        packageIdMap.put(pack, 0);

        // Number the components first, in a fixed order, so that the ids don't depend on the
        // HashMap's order; then the keys (which may refer to them), then the components.
        // Inline functions are named f_ and their hash code, which changes from run to run, so
        // they are renamed f_1, f_2, ... in the order they're first referred to, and come after
        // the other components in that order.
        List<Component> components = new ArrayList<>();
        TreeMap<String, Component> byName = new TreeMap<>();
        Map<UserFunction, Component> anonymous = new HashMap<>();
        for (Component c : pack.getComponentIndex().values()) {
            if (c.getActor() instanceof UserFunction
                    && ((UserFunction) c.getActor()).getFunctionName().hasURI(NamespaceUri.ANONYMOUS)) {
                anonymous.put((UserFunction) c.getActor(), c);
            } else {
                byName.put(c.getActor().getSymbolicName().toString(), c);
            }
        }
        components.addAll(byName.values());
        List<UserFunction> found = new ArrayList<>();
        for (Component c : byName.values()) {
            Actor actor = c.getActor();
            if (actor instanceof SimpleMode) {
                ((SimpleMode) actor).processRules(r -> {
                    if (r.getAction() instanceof TemplateRule) {
                        walk(((TemplateRule) r.getAction()).getBody(), found);
                    }
                });
            } else {
                walk(actor.getBody(), found);
            }
        }
        for (int i = 0; i < found.size(); i++) {
            UserFunction uf = found.get(i);
            uf.setFunctionName(new StructuredQName("anon", NamespaceUri.ANONYMOUS, "f_" + (i + 1)));
            if (anonymous.containsKey(uf)) {
                components.add(anonymous.remove(uf));
            }
        }
        if (!anonymous.isEmpty()) {
            throw new IllegalStateException("Inline functions not referred to: " + anonymous.size());
        }
        List<Component> hidden = field(pack, "hiddenComponents");
        components.addAll(hidden);
        for (Component c : components) {
            componentIdMap.putIfAbsent(c, componentIdMap.size());
        }

        pack.getKeyManager().exportKeys(out, componentIdMap);
        for (Component c : components) {
            currentMode[0] = c.getActor() instanceof Mode ? (Mode) c.getActor() : null;
            c.export(out, componentIdMap, packageIdMap);
            currentMode[0] = null;
        }
        TreeMap<String, Accumulator> accs = new TreeMap<>();
        for (Accumulator acc : pack.getAccumulatorRegistry().getAllAccumulators()) {
            accs.put(acc.getAccumulatorName().getEQName(), acc);
        }
        for (Accumulator acc : accs.values()) {
            acc.export(out, componentIdMap);
        }

        Properties defaults = field(pack, "defaultOutputProperties");
        if (defaults != null) {
            writeOutput(out, null, defaults);
        }
        Map<StructuredQName, Properties> named = field(pack, "namedOutputProperties");
        TreeMap<String, StructuredQName> names = new TreeMap<>();
        for (StructuredQName n : named.keySet()) {
            names.put(n.getEQName(), n);
        }
        for (StructuredQName n : names.values()) {
            writeOutput(out, n, named.get(n));
        }

        TreeMap<String, CharacterMap> cms = new TreeMap<>();
        for (CharacterMap cm : pack.getCharacterMapIndex()) {
            cms.put(cm.getName().getEQName(), cm);
        }
        for (CharacterMap cm : cms.values()) {
            cm.export(out);
        }
        SpaceStrippingRule rules = pack.getStripperRules();
        if (rules != null) {
            rules.export(out);
        }
        DecimalFormatManager dfm = pack.getDecimalFormatManager();
        dfm.getDefaultDecimalFormat().export(null, out);
        TreeMap<String, StructuredQName> dfNames = new TreeMap<>();
        for (StructuredQName n : dfm.getDecimalFormatNames()) {
            dfNames.put(n.getEQName(), n);
        }
        for (StructuredQName n : dfNames.values()) {
            dfm.getNamedDecimalFormat(n).export(n, out);
        }

        out.endElement();
        out.close();
    }

    static void walk(Expression e, List<UserFunction> found) {
        if (e == null) {
            return;
        }
        if (e instanceof UserFunctionReference) {
            UserFunction uf = ((UserFunctionReference) e).getNominalTarget();
            if (uf.getFunctionName().hasURI(NamespaceUri.ANONYMOUS) && !found.contains(uf)) {
                found.add(uf);
                walk(uf.getBody(), found);
            }
        }
        for (Operand o : e.operands()) {
            walk(o.getChildExpression(), found);
        }
    }

    static void writeOutput(ExpressionPresenter out, StructuredQName name, Properties props) {
        out.startElement("output");
        if (name != null) {
            out.emitAttribute("name", name);
        }
        for (String key : new TreeSet<>(props.stringPropertyNames())) {
            out.startElement("property");
            out.emitAttribute("name", key.startsWith("{") ? "Q" + key : key);
            out.emitAttribute("value", props.getProperty(key));
            out.endElement();
        }
        out.endElement();
    }
}
