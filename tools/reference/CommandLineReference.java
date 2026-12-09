// Prints what Saxon-HE's Java command line does, for CommandLineReferenceTests.cs: for each line
// of the inputs file, "name<tab>command<tab>arg<tab>arg...", where the command is "transform"
// (net.sf.saxon.Transform) or "query" (net.sf.saxon.Query), it runs the command in a new JVM in
// the directory given as the second argument, and prints
// "name: exit=N|out=...|err=...|file=..." with the exit code, standard output, standard error
// (without the JVM's "Picked up" lines), and the file out.xml if the command wrote it (it is then
// deleted). Line ends and tabs are shown as \n, \r and \t, and the directory's file: URI and path
// as {dir}.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;

public class CommandLineReference {
    public static void main(String[] a) throws Exception {
        File dir = new File(a[1]).getCanonicalFile();
        String java = Path.of(System.getProperty("java.home"), "bin", "java").toString();
        StringBuilder cp = new StringBuilder();
        for (String e : System.getProperty("java.class.path").split(File.pathSeparator)) {
            cp.append(cp.length() == 0 ? "" : File.pathSeparator).append(new File(e).getAbsolutePath());
        }
        for (String line : Files.readAllLines(Path.of(a[0]))) {
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split("\t", -1);
            List<String> cmd = new ArrayList<>(List.of(java, "-Duser.language=en", "-Duser.country=US", "-cp", cp.toString(),
                    f[1].equals("transform") ? "net.sf.saxon.Transform" : "net.sf.saxon.Query"));
            cmd.addAll(Arrays.asList(f).subList(2, f.length));
            File out = new File(dir, "out.xml");
            out.delete();
            ProcessBuilder pb = new ProcessBuilder(cmd).directory(dir);
            pb.environment().remove("JAVA_TOOL_OPTIONS");
            pb.environment().remove("_JAVA_OPTIONS");
            pb.redirectInput(ProcessBuilder.Redirect.from(new File(System.getProperty("os.name").startsWith("Windows") ? "NUL" : "/dev/null")));
            Process p = pb.start();
            ByteArrayOutputStream stdout = new ByteArrayOutputStream();
            ByteArrayOutputStream stderr = new ByteArrayOutputStream();
            Thread t1 = new Thread(() -> copy(p.getInputStream(), stdout));
            Thread t2 = new Thread(() -> copy(p.getErrorStream(), stderr));
            t1.start();
            t2.start();
            int code = p.waitFor();
            t1.join();
            t2.join();
            StringBuilder err = new StringBuilder();
            for (String l : stderr.toString(StandardCharsets.UTF_8).split("\n", -1)) {
                if (!l.startsWith("Picked up ")) {
                    err.append(l).append('\n');
                }
            }
            err.setLength(err.length() - 1);
            String file = "";
            if (out.exists()) {
                file = Files.readString(out.toPath(), StandardCharsets.UTF_8);
                out.delete();
            }
            System.out.println(f[0] + ": exit=" + code
                    + "|out=" + show(stdout.toString(StandardCharsets.UTF_8), dir)
                    + "|err=" + show(err.toString(), dir)
                    + "|file=" + show(file, dir));
        }
    }

    private static void copy(InputStream in, OutputStream out) {
        try {
            in.transferTo(out);
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }

    static String show(String s, File dir) {
        String uri = dir.toURI().toString();
        s = s.replace(uri, "{dir}/").replace(uri.replace("file:/", "file:///"), "{dir}/")
                .replace(dir.getPath() + File.separator, "{dir}/").replace(dir.getPath(), "{dir}");
        return s.replace("\\", "\\\\").replace("\r", "\\r").replace("\n", "\\n").replace("\t", "\\t");
    }
}
