// New in the port: not a port of a Saxon file. It compiles the regular expressions in
// tests/Saxon.Tests/Regex/RegexReference.inputs.txt with Saxon-HE's own engine
// (net.sf.saxon.regex.ARegularExpression) and prints what each gives for its input, one line
// each: the input line, then, separated by tabs, the compiled expression's answers or its error.
//
// An input line is "pattern<TAB>flags<TAB>input", optionally followed by "<TAB>replacement"
// (default "[$0]") and "<TAB>language" (default "XP31/XSD11", what XPath's functions use with
// Saxon's default XSD 1.1). In the pattern, input and replacement, \t, \n, \r and \\ stand for a
// tab, newline, carriage return and backslash, and a backslash, "u" and {hex} for any code point. A line starting
// with # is a comment.
//
// The answers are: matches(input), containsMatch(input), tokenize(input) (unless the expression
// matches the empty string; after 100 tokens it stops, with "...", since a zero-length match
// elsewhere also makes it endless), replace(input, replacement), and
// analyze(input), with each match's captured groups as the handler of processMatchingSubstring
// sees them: N(text) for a non-match, M(...) for a match, <n>...</n> for group n and
// <n@p=value/> for a group captured by a lookahead. An error is "!code message" (an error that
// isn't an XPathException is "!other").
//
// tests/Saxon.Tests/Regex/RegexReferenceTests.cs does the same with the C# port and checks it
// answers the same. CI's Java job runs this and fails if the committed
// RegexReference.expected.txt differs from what the Java says.
//
// Run (from the repository root, after building the Java reference):
//   java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/RegexReference.java \
//       tests/Saxon.Tests/Regex/RegexReference.inputs.txt > tests/Saxon.Tests/Regex/RegexReference.expected.txt
//
// Keep it in step with RegexReferenceTests.cs: same operations, same order, same formatting.
//
// Copyright (c) the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import net.sf.saxon.om.Item;
import net.sf.saxon.regex.ARegularExpression;
import net.sf.saxon.regex.RegexIterator;
import net.sf.saxon.regex.RegexMatchHandler;
import net.sf.saxon.str.StringView;
import net.sf.saxon.str.UnicodeBuilder;
import net.sf.saxon.str.UnicodeString;
import net.sf.saxon.trans.UncheckedXPathException;
import net.sf.saxon.trans.XPathException;
import net.sf.saxon.tree.iter.AtomicIterator;
import net.sf.saxon.value.StringValue;

import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.PrintStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;

public class RegexReference {

    static String esc(String s) {
        StringBuilder sb = new StringBuilder();
        s.codePoints().forEach(c -> {
            if (c == '\\') {
                sb.append("\\\\");
            } else if (c == '\n') {
                sb.append("\\n");
            } else if (c == '\r') {
                sb.append("\\r");
            } else if (c == '\t') {
                sb.append("\\t");
            } else if (c < 32 || c > 126) {
                sb.append("\\u{").append(Integer.toHexString(c)).append('}');
            } else {
                sb.appendCodePoint(c);
            }
        });
        return sb.toString();
    }

    static UnicodeString unesc(String s) {
        UnicodeBuilder ub = new UnicodeBuilder();
        for (int i = 0; i < s.length(); i++) {
            char c = s.charAt(i);
            if (c == '\\' && i + 1 < s.length()) {
                char d = s.charAt(++i);
                switch (d) {
                    case 't': ub.append('\t'); break;
                    case 'n': ub.append('\n'); break;
                    case 'r': ub.append('\r'); break;
                    case '\\': ub.append('\\'); break;
                    case 'u': {
                        int close = s.indexOf('}', i);
                        ub.append(Integer.parseInt(s.substring(i + 2, close), 16));
                        i = close;
                        break;
                    }
                    default: ub.append('\\'); ub.append(d); break;
                }
            } else {
                ub.append(c);
            }
        }
        return ub.toUnicodeString();
    }

    static String err(XPathException e) {
        return "!" + (e.getErrorCodeQName() == null ? "" : e.getErrorCodeQName().getLocalPart()) + " " + e.getMessage();
    }

    interface Run {
        String get() throws XPathException;
    }

    static String run(Run r) {
        try {
            return r.get();
        } catch (XPathException e) {
            return err(e);
        } catch (UncheckedXPathException e) {
            return err(e.getXPathException());
        } catch (Exception | StackOverflowError e) {
            return "!other";
        }
    }

    static String analyze(ARegularExpression re, UnicodeString input) throws XPathException {
        StringBuilder sb = new StringBuilder();
        RegexIterator iter = re.analyze(input);
        for (Item item; (item = iter.next()) != null; ) {
            if (iter.isMatching()) {
                sb.append("M(");
                iter.processMatchingSubstring(new RegexMatchHandler() {
                    public void characters(UnicodeString s) {
                        sb.append(s);
                    }
                    public void onGroupStart(int groupNumber) {
                        sb.append('<').append(groupNumber).append('>');
                    }
                    public void onGroupEnd(int groupNumber) {
                        sb.append("</").append(groupNumber).append('>');
                    }
                    public void onLookaheadGroup(int groupNumber, int position, UnicodeString value) {
                        sb.append('<').append(groupNumber).append('@').append(position).append('=').append(value).append("/>");
                    }
                });
                sb.append(')');
            } else {
                sb.append("N(").append(item.getStringValue()).append(')');
            }
        }
        return sb.toString();
    }

    public static void main(String[] args) throws Exception {
        List<String> lines = Files.readAllLines(Path.of(args[0]), StandardCharsets.UTF_8);
        StringBuilder out = new StringBuilder();
        for (String line : lines) {
            if (line.isEmpty() || line.startsWith("#")) {
                continue;
            }
            String[] f = line.split("\t", -1);
            UnicodeString pattern = unesc(f[0]);
            String flags = f.length > 1 ? f[1] : "";
            UnicodeString input = unesc(f.length > 2 ? f[2] : "");
            UnicodeString replacement = unesc(f.length > 3 && !f[3].isEmpty() ? f[3] : "[$0]");
            String language = f.length > 4 ? f[4] : "XP31/XSD11";
            List<String> results = new ArrayList<>();
            ARegularExpression re;
            try {
                re = new ARegularExpression(pattern, flags, language, new ArrayList<>(), null);
            } catch (XPathException e) {
                out.append(line).append('\t').append(esc(err(e))).append('\n');
                continue;
            } catch (Exception | StackOverflowError e) {
                out.append(line).append('\t').append("!other").append('\n');
                continue;
            }
            results.add(run(() -> String.valueOf(re.matches(input))));
            results.add(run(() -> String.valueOf(re.containsMatch(input))));
            boolean nullable = re.matches(StringView.of(""));
            results.add(nullable ? "-" : run(() -> {
                List<String> tokens = new ArrayList<>();
                AtomicIterator iter = re.tokenize(input);
                for (StringValue s; (s = (StringValue) iter.next()) != null; ) {
                    if (tokens.size() == 100) {
                        tokens.add("...");
                        break;
                    }
                    tokens.add(s.getStringValue());
                }
                return "[" + String.join("|", tokens) + "]";
            }));
            results.add(run(() -> re.replace(input, replacement).toString()));
            results.add(run(() -> analyze(re, input)));
            out.append(line);
            for (String r : results) {
                out.append('\t').append(esc(r));
            }
            out.append('\n');
        }
        // UTF-8 whatever the platform default, so non-ASCII answers come out the same everywhere.
        PrintStream stdout = new PrintStream(new FileOutputStream(FileDescriptor.out), true, StandardCharsets.UTF_8);
        stdout.print(out);
        stdout.flush();
    }
}
