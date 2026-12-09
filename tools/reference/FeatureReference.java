// Prints what Saxon-HE's Java does with configuration features, for FeatureReferenceTests.cs:
// for each line of the inputs file, "name<tab>feature<tab>value" (a value "#int:N" is an
// Integer, "#true" and "#false" are Booleans, "#get" only reads the feature, anything else is a
// String), a new Processor sets the feature and prints what getConfigurationProperty then
// gives, or the exception.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.s9api.*;
import net.sf.saxon.lib.*;
import java.nio.file.*;

public class FeatureReference {
    public static void main(String[] a) throws Exception {
        for (String line : Files.readAllLines(Path.of(a[0]))) {
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split("\t", -1);
            String result;
            try {
                Processor p = new Processor(false);
                p.getUnderlyingConfiguration().setLogger(StandardLogger.makeLogger(new java.io.PrintStream(java.io.OutputStream.nullOutputStream())));
                String feature = f[1].startsWith("http:") ? f[1] : "http://saxon.sf.net/feature/" + f[1];
                if (!f[2].equals("#get")) {
                    Object value = f[2].startsWith("#int:") ? (Object) Integer.valueOf(f[2].substring(5))
                            : f[2].equals("#true") ? (Object) Boolean.TRUE
                            : f[2].equals("#false") ? (Object) Boolean.FALSE
                            : f[2];
                    p.setConfigurationProperty(feature, value);
                }
                result = String.valueOf(p.getConfigurationProperty(feature));
            } catch (Throwable e) {
                result = "!" + e.getClass().getSimpleName() + " " + e.getMessage();
            }
            System.out.println(f[0] + ": " + result);
        }
    }
}
