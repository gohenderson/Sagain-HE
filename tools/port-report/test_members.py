"""Tests of members.py's scanner: python3 -m unittest tools/port-report/test_members.py"""

import importlib.util
import os
import sys
import unittest

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import members  # noqa: E402

_spec = importlib.util.spec_from_file_location("port_report", os.path.join(HERE, "port-report.py"))
port_report = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(port_report)


def scan_cs(text):
    return members.scan(port_report.strip_code(text, True), text, True)


class ScanTest(unittest.TestCase):
    def test_property_under_an_attribute_with_a_named_argument(self):
        found = scan_cs(
            "public class Foo\n"
            "{\n"
            "    /// <summary>A bar (Java <c>getBar</c>).</summary>\n"
            "    [SuppressMessage(\"Design\", \"CA1034\", Justification = \"As in the Java.\")]\n"
            "    public int Bar { get; set; }\n"
            "\n"
            "    public void Baz() { }\n"
            "}\n")
        self.assertEqual([(m.kind, m.name, m.line) for m in found],
                         [("type", "Foo", 1), ("property", "Bar", 4), ("method", "Baz", 7)])
        self.assertIn("getBar", found[1].doc)

    def test_preprocessor_lines(self):
        found = scan_cs(
            "public class Foo\n"
            "{\n"
            "#pragma warning disable CA1034, CA1040 // A marker\n"
            "    public interface IQ\n"
            "    {\n"
            "    }\n"
            "#pragma warning restore CA1034, CA1040\n"
            "\n"
            "    /// <summary>The values (Java <c>getValues</c>).</summary>\n"
            "#pragma warning disable CA1819\n"
            "    public int[] Values { get; set; }\n"
            "#pragma warning restore CA1819\n"
            "\n"
            "#pragma warning disable CA1810\n"
            "    static Foo()\n"
            "    {\n"
            "    }\n"
            "#pragma warning restore CA1810\n"
            "}\n")
        self.assertEqual([(m.kind, m.name) for m in found],
                         [("type", "Foo"), ("type", "IQ"), ("property", "Values"), ("ctor", "Foo")])
        self.assertIn("getValues", found[2].doc)

    def test_field_initializer_with_braces(self):
        found = scan_cs(
            "public class Foo\n"
            "{\n"
            "    [Obsolete(\"x\")]\n"
            "    private static readonly int[] A = { 1, 2 };\n"
            "    public int B { get; } = 3;\n"
            "}\n")
        self.assertEqual([(m.kind, m.name) for m in found],
                         [("type", "Foo"), ("field", "A"), ("property", "B")])

    def test_generic_method_returning_a_generic_type(self):
        found = scan_cs(
            "public static class Foo\n"
            "{\n"
            "    public static List<T> ListOfOne<T>(T element) => [element];\n"
            "    public static Dictionary<K, List<V>> Group<K, V>(IEnumerable<V> items, Func<V, K> key) { return null; }\n"
            "}\n")
        self.assertEqual([(m.kind, m.name, m.params) for m in found],
                         [("type", "Foo", None), ("method", "ListOfOne", 1), ("method", "Group", 2)])


if __name__ == "__main__":
    unittest.main()
