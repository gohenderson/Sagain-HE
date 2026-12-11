// Prints what Saxon-HE's Java Configuration answers for the members ConfigurationTests.cs checks:
// one "name: value" line each, or "name: !Exception message" where it throws.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.Configuration;
import net.sf.saxon.lib.Feature;
import net.sf.saxon.lib.FeatureKeys;
import net.sf.saxon.lib.ErrorReporter;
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
    }
}
