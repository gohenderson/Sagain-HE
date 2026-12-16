// New in the port: validates e-invoices with the published Peppol BIS Billing 3 and EN 16931
// business rules, which are Schematron run as XSLT, and checks each result against the unit
// tests their authors publish with them.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Lib;

namespace Sagain.Tests.Peppol;

/// <summary>
/// Runs the EN 16931 UBL rules (CEN's published XSLT) and the Peppol BIS Billing 3 UBL rules
/// (OpenPeppol's Schematron, compiled to XSLT by SchXslt on the port) over the VEFA unit tests that
/// come with them: each test is an invoice or credit note with the rules it must break (an error or
/// a warning) or must pass. The rules, tests and SchXslt aren't committed;
/// <c>tools/fetch-peppol.sh</c> fetches them, and the tests run when <c>SAGAIN_PEPPOL_DIR</c>
/// names where (TESTING.md). Without it they are skipped.
/// </summary>
public class PeppolValidationTests
{
    private const string Vefa = "http://difi.no/xsd/vefa/validator/1.0";
    private const string Svrl = "http://purl.oclc.org/dsdl/svrl";

    private static readonly string? Dir = Environment.GetEnvironmentVariable("SAGAIN_PEPPOL_DIR");

    private static readonly Lazy<Validator> Shared = new(() => new Validator(Dir!));

    // The unit test files, relative to SAGAIN_PEPPOL_DIR, or a placeholder that skips.
    public static TheoryData<string> UnitTestFiles()
    {
        var data = new TheoryData<string>();
        if (Dir is null)
        {
            data.Add("");
            return data;
        }
        foreach (var sub in new[] { "en16931/test/Invoice-unit-UBL", "en16931/test/CreditNote-unit-UBL", "bis/rules/unit-UBL-PEPPOL" })
        {
            foreach (var file in Directory.GetFiles(Path.Combine(Dir, sub), "*.xml").OrderBy(f => f, StringComparer.Ordinal))
            {
                data.Add(Relative(file));
            }
        }
        return data;
    }

    // The example invoices, which break no rule.
    public static TheoryData<string> ExampleFiles()
    {
        var data = new TheoryData<string>();
        if (Dir is null)
        {
            data.Add("");
            return data;
        }
        foreach (var sub in new[] { "bis/rules/examples", "en16931/ubl/examples" })
        {
            foreach (var file in Directory.GetFiles(Path.Combine(Dir, sub)).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    data.Add(Relative(file));
                }
            }
        }
        return data;
    }

    // A path relative to SAGAIN_PEPPOL_DIR (.NET Framework has no Path.GetRelativePath).
    private static string Relative(string file) => file.Substring(Dir!.TrimEnd('/', '\\').Length + 1).Replace('\\', '/');

    private static void SkipIfNotFetched()
    {
        if (Dir is null)
        {
            Assert.Skip("SAGAIN_PEPPOL_DIR isn't set: run tools/fetch-peppol.sh and set it (TESTING.md)");
        }
    }

    [Theory]
    [MemberData(nameof(UnitTestFiles))]
    public void TheRulesFireAsTheirUnitTestsExpect(string file)
    {
        SkipIfNotFetched();
        var v = Shared.Value;
        var testSet = v.Builder.Build(new FileInfo(Path.Combine(Dir!, file)));
        var configuration = v.XPath.EvaluateSingle("string(v:testSet/@configuration)", testSet)!.ToString();
        if (!configuration.Contains("ubl", StringComparison.Ordinal))
        {
            return; // a CII test filed among the UBL ones
        }
        // CEN's tests (tc434-ubl) are for the EN 16931 rules alone; Peppol's for both sets.
        var peppol = configuration.StartsWith("peppolbis", StringComparison.Ordinal);
        var problems = new List<string>();
        var n = 0;
        foreach (var test in v.XPath.Evaluate("v:testSet/v:test", testSet).Cast<XdmNode>())
        {
            n++;
            var document = (XdmNode)v.XPath.EvaluateSingle("*[not(self::v:assert)]", test)!;
            var fired = v.Validate(document, peppol);
            foreach (var expected in v.XPath.Evaluate("v:assert/(v:error | v:warning | v:success)", test).Cast<XdmNode>())
            {
                var id = expected.StringValue.Trim();
                var kind = expected.NodeName!.LocalName;
                fired.TryGetValue(id, out var flag);
                var ok = kind switch
                {
                    "success" => flag is null,
                    "error" => flag is "fatal" or "error",
                    _ => flag is "warning",
                };
                if (!ok)
                {
                    problems.Add($"test {n}: expected {kind} for {id}, got {flag ?? "nothing"}");
                }
            }
        }
        Assert.True(n > 0, file + " has no tests");
        Assert.True(problems.Count == 0, file + ":\n" + string.Join("\n", problems));
    }

    [Theory]
    [MemberData(nameof(ExampleFiles))]
    public void TheExamplesBreakNoRule(string file)
    {
        SkipIfNotFetched();
        var v = Shared.Value;
        var doc = v.Builder.Build(new FileInfo(Path.Combine(Dir!, file)));
        // CEN's examples meet EN 16931 but not always Peppol's extra rules.
        var peppol = file.StartsWith("bis/", StringComparison.Ordinal);
        var errors = v.Validate(doc, peppol).Where(f => f.Value is "fatal" or "error").Select(f => f.Key).ToList();
        Assert.True(errors.Count == 0, file + " breaks " + string.Join(", ", errors));
    }

    private sealed class Validator
    {
        private readonly XsltExecutable _cen;
        private readonly XsltExecutable _peppol;

        public Validator(string dir)
        {
            var proc = new Processor();
            Builder = proc.NewDocumentBuilder();
            var xpath = proc.NewXPathCompiler();
            xpath.DeclareNamespace("v", Vefa);
            xpath.DeclareNamespace("svrl", Svrl);
            XPath = xpath;
            var compiler = proc.NewXsltCompiler();
            _cen = compiler.Compile(new FileInfo(Path.Combine(dir, "en16931/ubl/xslt/EN16931-UBL-validation.xslt")));
            // Compile the Peppol Schematron to XSLT with SchXslt, on the port.
            var schxslt = compiler.Compile(new FileInfo(Path.Combine(dir, "schxslt/xslt/2.0/pipeline-for-svrl.xsl"))).Load30();
            var sch = Builder.Build(new FileInfo(Path.Combine(dir, "bis/rules/sch/PEPPOL-EN16931-UBL.sch")));
            var xsl = new XdmDestination();
            schxslt.ApplyTemplates(sch, xsl);
            _peppol = compiler.Compile(xsl.XdmNode!);
        }

        public DocumentBuilder Builder { get; }

        public XPathCompiler XPath { get; }

        // The rules a document breaks, by id, with their flags ("fatal", "warning" and so on):
        // the EN 16931 rules, and the Peppol ones as well if asked.
        public Dictionary<string, string> Validate(XdmNode document, bool peppol)
        {
            if (document.NodeKind != XdmNodeKind.Document)
            {
                document = Builder.Build(new StreamSource(new StringReader(document.ToString()), null));
            }
            var fired = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var rules in peppol ? new[] { _cen, _peppol } : new[] { _cen })
            {
                var svrl = new XdmDestination();
                var transformer = rules.Load30();
                transformer.SetGlobalContextItem(document); // the Peppol rules' global variables read it
                transformer.ApplyTemplates(document, svrl);
                foreach (var failure in XPath.Evaluate("//svrl:failed-assert | //svrl:successful-report", svrl.XdmNode).Cast<XdmNode>())
                {
                    var id = failure.GetAttributeValue(new QName("id")) ?? "";
                    fired[id] = failure.GetAttributeValue(new QName("flag")) ?? "error";
                }
            }
            return fired;
        }
    }
}
