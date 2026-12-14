// New in the port: times the benchmark workloads on the Java Saxon-HE, exactly as the C#
// harness's "compare" mode does on the port (bench/README.md). Not part of Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.
//
// java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" bench/java/SaxonBench.java \
//     [--warmup s] [--measure s] [workload ...]

import net.sf.saxon.s9api.*;

import javax.xml.transform.stream.StreamSource;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.security.MessageDigest;
import java.util.*;

public class SaxonBench {

    record Workload(String name, String kind, String file, String input) {}

    static Path folder;
    static final Map<String, byte[]> inputs = new HashMap<>();

    public static void main(String[] args) throws Exception {
        double warmup = 3, measure = 5;
        List<String> only = new ArrayList<>();
        for (int i = 0; i < args.length; i++) {
            switch (args[i]) {
                case "--warmup" -> warmup = Double.parseDouble(args[++i]);
                case "--measure" -> measure = Double.parseDouble(args[++i]);
                default -> only.add(args[i]);
            }
        }
        String env = System.getenv("SAGAIN_BENCH_WORKLOADS");
        folder = Paths.get(env != null && !env.isEmpty() ? env : "bench/workloads").toAbsolutePath().normalize();
        List<Workload> workloads = new ArrayList<>();
        for (String line : Files.readAllLines(folder.resolve("workloads.txt"))) {
            line = line.trim();
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] f = line.split("\\s+");
            workloads.add(new Workload(f[0], f[1], f[2].equals("-") ? null : f[2], f[3].equals("-") ? null : f[3]));
        }
        System.out.println("# engine\tJava " + System.getProperty("java.version") + " Saxon-HE "
                + new Processor(false).getSaxonProductVersion() + "; "
                + Runtime.getRuntime().availableProcessors() + " CPUs; " + System.getProperty("os.name"));
        System.out.println("# workload\tfirst_ms\tmedian_ms\tmean_ms\tmin_ms\truns\talloc_kb\toutput_bytes\toutput_sha256");
        for (Workload w : workloads) {
            if (!only.isEmpty() && !only.contains(w.name())) continue;
            Runner runner = new Runner(w);
            runner.setup();
            ByteArrayOutputStream memory = new ByteArrayOutputStream();
            long start = System.nanoTime();
            runner.run(memory);
            double first = (System.nanoTime() - start) / 1e6;
            byte[] bytes = memory.toByteArray();
            String sha = HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(bytes));

            loop(runner, warmup, 5);
            com.sun.management.ThreadMXBean threads =
                    (com.sun.management.ThreadMXBean) java.lang.management.ManagementFactory.getThreadMXBean();
            long allocated = threads.getCurrentThreadAllocatedBytes();
            List<Double> times = loop(runner, measure, 10);
            double allocKb = (threads.getCurrentThreadAllocatedBytes() - allocated) / 1024.0 / times.size();
            Collections.sort(times);
            double mean = times.stream().mapToDouble(Double::doubleValue).average().orElse(0);
            System.out.println(String.join("\t", w.name(), f(first), f(times.get(times.size() / 2)), f(mean),
                    f(times.get(0)), String.valueOf(times.size()), f(allocKb), String.valueOf(bytes.length), sha));
        }
    }

    static List<Double> loop(Runner runner, double seconds, int minRuns) throws Exception {
        List<Double> times = new ArrayList<>();
        long total = System.nanoTime();
        while (times.size() < minRuns || (System.nanoTime() - total) / 1e9 < seconds) {
            long start = System.nanoTime();
            runner.run(OutputStream.nullOutputStream());
            times.add((System.nanoTime() - start) / 1e6);
        }
        return times;
    }

    static String f(double ms) {
        return String.format(Locale.ROOT, "%.3f", ms);
    }

    // The input documents, shared with the C# harness in bench/.data (see Inputs.cs).
    static synchronized byte[] input(String name) throws Exception {
        byte[] cached = inputs.get(name);
        if (cached != null) return cached;
        Path data = folder.resolve("../.data").normalize();
        Path path = data.resolve(name + ".xml");
        if (!Files.exists(path)) {
            Files.createDirectories(data);
            Processor processor = new Processor(false);
            XQueryExecutable query = processor.newXQueryCompiler()
                    .compile(Files.readString(folder.resolve("gen-" + name + ".xq")));
            Path temp = data.resolve(name + ".xml.tmp");
            try (OutputStream out = Files.newOutputStream(temp)) {
                query.load().run(processor.newSerializer(out));
            }
            Files.move(temp, path, StandardCopyOption.REPLACE_EXISTING);
        }
        byte[] bytes = Files.readAllBytes(path);
        inputs.put(name, bytes);
        return bytes;
    }

    // Does what WorkloadRunner.cs does, through s9api.
    static final class Runner {
        final Workload w;
        final Processor processor = new Processor(false);
        String source = "";
        byte[] input = new byte[0];
        XdmNode document;
        XPathExecutable xpath;
        XQueryExecutable xquery;
        XsltExecutable xslt;

        Runner(Workload w) {
            this.w = w;
        }

        void setup() throws Exception {
            if (w.file() != null) source = Files.readString(folder.resolve(w.file()), StandardCharsets.UTF_8);
            if (w.input() != null) {
                input = input(w.input());
                if (!w.kind().equals("parse")) document = build();
            }
            switch (w.kind()) {
                case "xpath" -> xpath = processor.newXPathCompiler().compile(source);
                case "xquery" -> xquery = processor.newXQueryCompiler().compile(source);
                case "xslt" -> xslt = compileXslt();
                default -> { }
            }
        }

        void run(OutputStream output) throws Exception {
            switch (w.kind()) {
                case "parse" -> build();
                case "xpath" -> {
                    XPathSelector selector = xpath.load();
                    selector.setContextItem(document);
                    processor.newSerializer(output).serializeXdmValue(selector.evaluate());
                }
                case "xquery" -> {
                    XQueryEvaluator evaluator = xquery.load();
                    if (document != null) evaluator.setContextItem(document);
                    evaluator.run(processor.newSerializer(output));
                }
                case "xslt" -> {
                    Xslt30Transformer transformer = xslt.load30();
                    transformer.setGlobalContextItem(document);
                    transformer.applyTemplates(document, transformer.newSerializer(output));
                }
                case "compile-xquery" -> processor.newXQueryCompiler().compile(source);
                case "compile-xslt" -> compileXslt();
                default -> throw new IllegalStateException("Unknown kind " + w.kind());
            }
        }

        XdmNode build() throws SaxonApiException {
            return processor.newDocumentBuilder().build(new StreamSource(new ByteArrayInputStream(input)));
        }

        XsltExecutable compileXslt() throws Exception {
            Path path = folder.resolve(w.file());
            return processor.newXsltCompiler().compile(
                    new StreamSource(new ByteArrayInputStream(Files.readAllBytes(path)), path.toUri().toString()));
        }
    }
}
