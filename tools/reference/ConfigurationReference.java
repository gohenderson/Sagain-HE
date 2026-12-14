// Prints what Saxon-HE's Java Configuration answers for the members ConfigurationTests.cs checks:
// one "name: value" line each, or "name: !Exception message" where it throws.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.lib.Feature;
import net.sf.saxon.lib.FeatureKeys;
import net.sf.saxon.lib.DirectResourceResolver;
import net.sf.saxon.lib.ErrorReporter;
import net.sf.saxon.lib.ProtocolRestrictor;
import net.sf.saxon.lib.ResourceRequest;
import net.sf.saxon.s9api.Processor;
import java.net.URI;
import net.sf.saxon.lib.ModuleURIResolver;
import net.sf.saxon.lib.StandardModuleURIResolver;
import net.sf.saxon.om.NamespaceUri;
import net.sf.saxon.om.StructuredQName;
import net.sf.saxon.trans.XPathException;

public class ConfigurationReference {
    interface Body { Object run() throws Exception; }

    static void show(String name, Body body) {
        String result;
        try {
            result = String.valueOf(body.run());
        } catch (Throwable e) {
            result = "!" + e.getClass().getSimpleName() + " " + e.getMessage();
        }
        System.out.println(name + ": " + result);
    }

    public static void main(String[] a) {
        show("newConfiguration.edition", () -> Configuration.newConfiguration().getEditionCode());
        show("newLicensedConfiguration.edition", () -> Configuration.newLicensedConfiguration().getEditionCode());
        show("label.default", () -> new Configuration().getLabel());
        show("label.set", () -> { Configuration c = new Configuration(); c.setLabel("main"); return c.getLabel(); });
        show("processor.default", () -> new Configuration().getProcessor());
        for (int f : new int[]{1, 2, 4, 8}) {
            show("isLicensedFeature." + f, () -> new Configuration().isLicensedFeature(f));
        }
        show("requireProfessionalLicense", () -> { new Configuration().requireProfessionalLicense("XQuery Update"); return "ok"; });
        show("xmlVersion.default", () -> new Configuration().getXMLVersion());
        show("xmlVersion.feature10", () -> { Configuration c = new Configuration(); c.setConfigurationProperty(Feature.XML_VERSION, "1.0"); return c.getXMLVersion(); });
        show("mapSpecVersion", () -> new Configuration().getMapSpecVersion());
        show("permittedOptimizerOptions", () -> new Configuration().getPermittedOptimizerOptions());
        show("optimizationLevel.all", () -> { Configuration c = new Configuration(); c.setConfigurationProperty(Feature.OPTIMIZATION_LEVEL, "lvmtgjxs"); return c.getOptimizerOptions(); });
        show("isStreamabilityEnabled", () -> new Configuration().isStreamabilityEnabled());
        show("isExtensionElementAvailable", () -> new Configuration().isExtensionElementAvailable(
                new StructuredQName("saxon", NamespaceUri.SAXON, "while")));
        show("vendorFunctionSet", () -> new Configuration().getVendorFunctionSet().getClass().getSimpleName());
        show("schemaValidationMode.default", () -> new Configuration().getSchemaValidationMode());
        show("schemaValidationMode.feature", () -> { Configuration c = new Configuration(); c.setConfigurationProperty(Feature.SCHEMA_VALIDATION_MODE, "lax"); return c.getSchemaValidationMode(); });
        show("schemaValidationMode.set", () -> { Configuration c = new Configuration(); c.setSchemaValidationMode(1); return c.getConfigurationProperty(Feature.SCHEMA_VALIDATION_MODE); });
        show("validation.default", () -> new Configuration().isValidation());
        show("validation.false", () -> { Configuration c = new Configuration(); c.setValidation(false); return c.isValidation(); });
        show("xIncludeAware.default", () -> new Configuration().isXIncludeAware());
        show("xIncludeAware.false", () -> { Configuration c = new Configuration(); c.setXIncludeAware(false); return c.getConfigurationProperty(Feature.XINCLUDE); });
        show("stripsAll.default", () -> new Configuration().isStripsAllWhiteSpace());
        show("stripsAll.all", () -> { Configuration c = new Configuration(); c.setConfigurationProperty(Feature.STRIP_WHITESPACE, "all"); return c.isStripsAllWhiteSpace(); });
        show("stripsAll.ignorable", () -> { Configuration c = new Configuration(); c.setConfigurationProperty(Feature.STRIP_WHITESPACE, "ignorable"); return c.isStripsAllWhiteSpace(); });
        show("setBooleanProperty.feature", () -> { Configuration c = new Configuration(); c.setBooleanProperty(Feature.TIMING, true); return c.getBooleanProperty(Feature.TIMING); });
        show("setBooleanProperty.name", () -> { Configuration c = new Configuration(); c.setBooleanProperty(FeatureKeys.STABLE_UNPARSED_TEXT, true); return c.getBooleanProperty(Feature.STABLE_UNPARSED_TEXT); });
        show("setBooleanProperty.notBoolean", () -> { new Configuration().setBooleanProperty(FeatureKeys.DEFAULT_COLLATION, true); return "ok"; });
        show("setParameterizedURIResolver", () -> { Configuration c = new Configuration(); c.setParameterizedURIResolver(); return c.getBooleanProperty(Feature.RECOGNIZE_URI_QUERY_PARAMETERS); });
        show("moduleURIResolver.default", () -> new Configuration().getModuleURIResolver());
        show("moduleURIResolver.set", () -> { Configuration c = new Configuration(); ModuleURIResolver r = new StandardModuleURIResolver(c); c.setModuleURIResolver(r);
            return c.getModuleURIResolver() == r && c.getDefaultStaticQueryContext().getModuleURIResolver() == r; });
        show("reportFatalError", () -> {
            Configuration c = new Configuration();
            int[] count = {0};
            c.setErrorReporterFactory(config -> (ErrorReporter) err -> count[0]++);
            XPathException e = new XPathException("oops", "FOER0000");
            c.reportFatalError(e);
            c.reportFatalError(e);
            return count[0] + " " + e.hasBeenReported();
        });
        show("allowedProtocols.default", () -> new Configuration().getConfigurationProperty(Feature.ALLOWED_PROTOCOLS));
        for (String rule : new String[]{"file,http", "#none", ""}) {
            show("allowedProtocols.set." + rule, () -> { Configuration c = new Configuration(); c.setConfigurationProperty(Feature.ALLOWED_PROTOCOLS, rule);
                return "[" + c.getConfigurationProperty(Feature.ALLOWED_PROTOCOLS) + "] [" + c.getProtocolRestrictor() + "]"; });
        }
        String[] rules = {"all", " all ", "", "file", "file, http", "http,  https,", "HTTP", "jar:file", "jar:FILE", "jar:", "file,,http"};
        String[] uris = {"file:/a/b.xml", "http://example.com/x", "https://example.com/x", "HTTP://example.com/x",
                "jar:file:/a.zip!/b.xml", "jar:http://example.com/a.zip!/b", "urn:x", "rel/b.xml", ""};
        for (String rule : rules) {
            for (String uri : uris) {
                show("protocolRestrictor[" + rule + "].test(" + uri + ")", () -> new ProtocolRestrictor(rule).test(URI.create(uri)));
            }
        }
        show("protocolRestrictor.badUri", () -> new ProtocolRestrictor("file").test(URI.create("a b")));
        for (String uri : new String[]{"http://example.com/x.xml", "jar:file:/no/such.zip!/b.xml", "a b"}) {
            show("resourceResolver.file(" + uri + ")", () -> {
                Configuration c = new Configuration();
                c.setConfigurationProperty(Feature.ALLOWED_PROTOCOLS, "file");
                ResourceRequest r = new ResourceRequest();
                r.uri = uri;
                r.nature = ResourceRequest.XML_NATURE;
                return c.getResourceResolver().resolve(r);
            });
            show("directResourceResolver.file(" + uri + ")", () -> {
                Configuration c = new Configuration();
                c.setConfigurationProperty(Feature.ALLOWED_PROTOCOLS, "file");
                ResourceRequest r = new ResourceRequest();
                r.uri = uri;
                r.nature = ResourceRequest.XML_NATURE;
                return new DirectResourceResolver(c).resolve(r);
            });
        }
        for (String expr : new String[]{"doc('http://example.com/x.xml')", "unparsed-text('http://example.com/x.txt')",
                "collection('http://example.com/c')", "doc-available('http://example.com/x.xml')"}) {
            show("xpath.allowedProtocols.file(" + expr + ")", () -> {
                Configuration c = new Configuration();
                c.setConfigurationProperty(Feature.ALLOWED_PROTOCOLS, "file");
                try {
                    return new Processor(c).newXPathCompiler().evaluate(expr, null).toString();
                } catch (Exception e) {
                    return "error: " + e.getMessage();
                }
            });
        }
    }
}
