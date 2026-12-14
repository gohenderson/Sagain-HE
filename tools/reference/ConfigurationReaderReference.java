// New in the port: not a port of a Saxon file. Reads each configuration file in
// tests/Saxon.Tests/Trans/ConfigurationReaderReference.inputs.txt with Saxon-HE's Java
// (Configuration.readConfiguration, so net.sf.saxon.trans.ConfigurationReader) and prints what
// the resulting configuration holds, or the error. ConfigurationReaderReferenceTests.cs does the
// same on the C# port and expects the same answers.
//
// Each input line is "NAME<TAB>XML", the configuration file on one line; its base URI is
// file:/config/NAME.xml. Lines starting with # are comments.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.lib.CatalogResourceResolver;
import net.sf.saxon.lib.Feature;
import net.sf.saxon.lib.ResourceResolver;
import net.sf.saxon.lib.StringCollator;
import net.sf.saxon.om.GroundedValue;
import net.sf.saxon.om.StructuredQName;
import net.sf.saxon.str.StringView;
import net.sf.saxon.style.PackageVersionRanges;
import net.sf.saxon.trans.packages.PackageDetails;
import net.sf.saxon.trans.packages.PackageLibrary;
import org.xmlresolver.ResolverFeature;

import javax.xml.transform.stream.StreamSource;
import java.io.PrintStream;
import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.TreeMap;

public class ConfigurationReaderReference {

    @SuppressWarnings("unchecked")
    static final Feature<Object>[] FEATURES = new Feature[]{
            Feature.ALLOWED_PROTOCOLS, Feature.LINE_NUMBERING, Feature.DEFAULT_COLLATION,
            Feature.DEFAULT_LANGUAGE, Feature.DEFAULT_COUNTRY, Feature.STRIP_WHITESPACE, Feature.TREE_MODEL_NAME,
            Feature.RECOGNIZE_URI_QUERY_PARAMETERS, Feature.TIMING, Feature.XQUERY_DEFAULT_ELEMENT_NAMESPACE,
            Feature.XQUERY_INHERIT_NAMESPACES, Feature.XQUERY_PRESERVE_BOUNDARY_SPACE, Feature.XSLT_INITIAL_TEMPLATE,
            Feature.XSLT_INITIAL_MODE, Feature.DISABLE_XSL_EVALUATE, Feature.XSLT_ENABLE_ASSERTIONS,
            Feature.REGEX_BACKTRACKING_LIMIT, Feature.EAGER_EVALUATION, Feature.SUPPRESS_XPATH_WARNINGS
    };

    public static void main(String[] args) throws Exception {
        // defaultCountry comes from the JVM locale; pin it so the answers don't depend on the
        // machine (a C locale gives "", where the port's invariant culture gives "US").
        Locale.setDefault(Locale.US);
        PrintStream out = new PrintStream(System.out, true, StandardCharsets.UTF_8);
        PrintStream realErr = System.err;
        for (String line : Files.readAllLines(Paths.get(args[0]), StandardCharsets.UTF_8)) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            int tab = line.indexOf('\t');
            String name = line.substring(0, tab);
            String xml = line.substring(tab + 1);
            Configuration config;
            // Warnings go to System.err; they aren't compared.
            System.setErr(new PrintStream(java.io.OutputStream.nullOutputStream()));
            try {
                config = Configuration.readConfiguration(
                        new StreamSource(new StringReader(xml), "file:/config/" + name + ".xml"));
            } catch (Throwable e) {
                out.println(name + ": !" + e.getClass().getSimpleName() + " " + e.getMessage());
                continue;
            } finally {
                System.setErr(realErr);
            }
            out.println(name + ": ok");
            show(out, "label", config.getLabel());
            for (Feature<Object> f : FEATURES) {
                Object v;
                try {
                    v = config.getConfigurationProperty(f);
                } catch (Throwable e) {
                    v = "!" + e.getClass().getSimpleName();
                }
                show(out, f.name.substring(f.name.lastIndexOf('/') + 1), v);
            }
            java.util.Properties sp = config.getDefaultSerializationProperties();
            for (String key : new java.util.TreeSet<>(sp.stringPropertyNames())) {
                show(out, "ser." + key, sp.getProperty(key));
            }
            show(out, "fileExtension.foo", config.getMediaTypeForFileExtension("foo"));
            StringCollator c = config.getCollation("http://example.com/c");
            show(out, "collation.c", c == null ? null : Integer.signum(c.compareStrings(StringView.of("a"), StringView.of("B"))) + " " + Integer.signum(c.compareStrings(StringView.of("b"), StringView.of("A"))));
            ResourceResolver rr = config.getResourceResolver();
            if (rr instanceof CatalogResourceResolver) {
                // Leave out the catalog the org.xmlresolver library has built in (the port has none).
                List<String> files = new java.util.ArrayList<>();
                List<String> all = ((CatalogResourceResolver) rr).getFeature(ResolverFeature.CATALOG_FILES);
                if (all != null) {
                    for (String f : all) {
                        if (!f.contains("/org/xmlresolver/xmlresolver/")) {
                            files.add(f);
                        }
                    }
                }
                show(out, "catalogFiles", files.isEmpty() ? null : files);
            } else {
                show(out, "resourceResolver", rr == null ? null : rr.getClass().getSimpleName());
            }
            PackageLibrary lib = config.getDefaultXsltCompilerInfo().getPackageLibrary();
            for (String p : new String[]{"p1", "p2", "urn:p3"}) {
                PackageDetails d = lib.findPackage(p, new PackageVersionRanges("*"));
                if (d != null) {
                    StringBuilder sb = new StringBuilder();
                    sb.append(d.nameAndVersion).append(" priority=").append(d.priority)
                            .append(" base=").append(d.baseName).append(" short=").append(d.shortName)
                            .append(" source=").append(d.sourceLocation == null ? null : d.sourceLocation.getSystemId())
                            .append(" export=").append(d.exportLocation == null ? null : d.exportLocation.getSystemId());
                    if (d.staticParams != null) {
                        Map<String, String> params = new TreeMap<>();
                        for (Map.Entry<StructuredQName, GroundedValue> e : d.staticParams.entrySet()) {
                            params.put(e.getKey().getEQName(), e.getValue() == null ? "null" : e.getValue().toShortString());
                        }
                        sb.append(" params=").append(params);
                    }
                    show(out, "package." + p, sb);
                }
            }
        }
    }

    static void show(PrintStream out, String key, Object value) {
        if (value != null) {
            out.println("  " + key + "=" + value);
        }
    }
}
