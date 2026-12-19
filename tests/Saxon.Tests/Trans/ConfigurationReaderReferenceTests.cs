// New in the port: reads each configuration file in ConfigurationReaderReference.inputs.txt with
// the port's ConfigurationReader and expects what tools/reference/ConfigurationReaderReference.java
// says Saxon-HE's Java gives (ConfigurationReaderReference.expected.txt), apart from the
// differences and Java bugs named in Expected below.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Sagain.Lib;
using Sagain.Lib.Catalog;
using Sagain.Om;
using Sagain.Str;
using Sagain.Style;
using Sagain.Trans;

namespace Sagain.Tests.Trans;

public class ConfigurationReaderReferenceTests
{
    private static readonly string[] Features =
    [
        FeatureKeys.AllowedProtocols, FeatureKeys.LineNumbering, FeatureKeys.DefaultCollation,
        FeatureKeys.DefaultLanguage, FeatureKeys.DefaultCountry, FeatureKeys.StripWhitespace, FeatureKeys.TreeModelName,
        FeatureKeys.RecognizeUriQueryParameters, FeatureKeys.Timing, FeatureKeys.XqueryDefaultElementNamespace,
        FeatureKeys.XqueryInheritNamespaces, FeatureKeys.XqueryPreserveBoundarySpace, FeatureKeys.XsltInitialTemplate,
        FeatureKeys.XsltInitialMode, FeatureKeys.DisableXslEvaluate, FeatureKeys.XsltEnableAssertions,
        FeatureKeys.RegexBacktrackingLimit, FeatureKeys.EagerEvaluation, FeatureKeys.SuppressXpathWarnings,
    ];

    private static string Dir => Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Trans");

    // As Java's String.valueOf.
    private static string JavaString(object value) => value switch
    {
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "null",
    };

    private static void Show(List<string> output, string key, object? value)
    {
        if (value is not null)
        {
            output.Add("  " + key + "=" + JavaString(value));
        }
    }

    private static List<string> RunAll()
    {
        var output = new List<string>();
        foreach (var line in File.ReadAllLines(Path.Combine(Dir, "ConfigurationReaderReference.inputs.txt")))
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            var tab = line.IndexOf('\t');
            var name = line.Substring(0, tab);
            var xml = line.Substring(tab + 1);
            Configuration config;
            var savedError = Console.Error;
            Console.SetError(TextWriter.Null); // warnings aren't compared
            try
            {
                config = Configuration.ReadConfiguration(new StreamSource(new StringReader(xml), "file:/config/" + name + ".xml"));
            }
            catch (Exception e)
            {
                var type = e is ArgumentException ? "IllegalArgumentException" : e.GetType().Name;
                output.Add(name + ": !" + type + " " + e.Message);
                continue;
            }
            finally
            {
                Console.SetError(savedError);
            }
            output.Add(name + ": ok");
            Show(output, "label", config.Label);
            foreach (var f in Features)
            {
                object? v;
                try
                {
                    v = config.GetConfigurationProperty(f);
                }
                catch (Exception e)
                {
                    v = "!" + e.GetType().Name;
                }
                Show(output, f.Substring(f.LastIndexOf('/') + 1), v);
            }
            var sp = config.DefaultSerializationProperties;
            foreach (var key in sp.PropertyNames.OrderBy(k => k, StringComparer.Ordinal))
            {
                Show(output, "ser." + key, sp.GetProperty(key));
            }
            Show(output, "fileExtension.foo", config.GetMediaTypeForFileExtension("foo"));
            var c = config.GetCollation("http://example.com/c");
            Show(output, "collation.c", c is null ? null :
                Math.Sign(c.CompareStrings(StringView.Of("a"), StringView.Of("B"))) + " " +
                Math.Sign(c.CompareStrings(StringView.Of("b"), StringView.Of("A"))));
            var rr = config.ResourceResolver;
            if (rr is CatalogResourceResolver crr)
            {
                var files = crr.GetFeature(ResolverFeatures.CatalogFiles);
                Show(output, "catalogFiles", files is null || files.Count == 0 ? null : "[" + string.Join(", ", files) + "]");
            }
            else
            {
                Show(output, "resourceResolver", rr?.GetType().Name);
            }
            var lib = config.DefaultXsltCompilerInfo.PackageLibrary;
            foreach (var p in new[] { "p1", "p2", "urn:p3" })
            {
                var d = lib.FindPackage(p, new PackageVersionRanges("*"));
                if (d is null)
                {
                    continue;
                }
                var sb = new System.Text.StringBuilder();
                sb.Append(d.NameAndVersion).Append(" priority=").Append(d.Priority.ToString(CultureInfo.InvariantCulture))
                    .Append(" base=").Append(d.BaseName ?? "null").Append(" short=").Append(d.ShortName ?? "null")
                    .Append(" source=").Append(d.SourceLocation?.SystemId ?? "null")
                    .Append(" export=").Append(d.ExportLocation?.SystemId ?? "null");
                if (d.StaticParams is not null)
                {
                    var parameters = d.StaticParams
                        .Select(e => (e.Key.EQName, e.Value?.ToShortString() ?? "null"))
                        .OrderBy(e => e.EQName, StringComparer.Ordinal)
                        .Select(e => e.EQName + "=" + e.Item2);
                    sb.Append(" params={").Append(string.Join(", ", parameters)).Append('}');
                }
                Show(output, "package." + p, sb.ToString());
            }
        }
        return output;
    }

    // The Java's answers, with the port's differences and the Java bugs it doesn't keep.
    private static List<string> Expected()
    {
        var expected = new List<string>();
        foreach (var raw in File.ReadAllLines(Path.Combine(Dir, "ConfigurationReaderReference.expected.txt")))
        {
            var line = raw;
            if (line.Length == 0)
            {
                continue;
            }
            // Java bug 142: getting XSLT_INITIAL_TEMPLATE or XSLT_INITIAL_MODE when it isn't set
            // throws NullPointerException; the port gives null.
            if (line is "  initialTemplate=!NullPointerException" or "  initialMode=!NullPointerException")
            {
                continue;
            }
            // The port's name (not Saxonica's "SaxonJ-HE"), and the .NET class an extension
            // function must extend.
            line = line.Replace("SaxonJ-HE", "Sagain-HE")
                .Replace("'net.sf.saxon.lib.ExtensionFunctionDefinition'", "'Sagain.Lib.ExtensionFunctionDefinition'");
            expected.Add(line);
        }
        return expected;
    }

    private static readonly Dictionary<string, string[]> PortAnswers = new()
    {
        // Java bug 138: an unknown element, or an invalid package version, fails with
        // NullPointerException; the port reports the error the message was meant to give.
        ["resourcesUnknown"] = ["resourcesUnknown: !XPathException Invalid configuration element widget"],
        ["xsltUnknownChild"] = ["xsltUnknownChild: !XPathException Invalid configuration element widget"],
        ["packageUnknownChild"] = ["packageUnknownChild: !XPathException Invalid configuration element param"],
        ["unknownSection"] = ["unknownSection: !XPathException Invalid configuration element widgets"],
        ["packageBadVersion"] = ["packageBadVersion: !XPathException Invalid configuration property package/@version. Supplied value: 'x.y'; required: 'null'"],
        // Java bug 140: withParam with no select goes on to parse null.
        ["packageParamNoSelect"] = ["packageParamNoSelect: !XPathException Missing configuration property withParam/@select"],
        // Java bug 139: withParam's select="1 + 2" fails with NullPointerException; the port
        // gives what the Java gives for select="3" (packagesLiteral).
        ["packages"] = ["=packagesLiteral"],
        // Saxon-PE isn't ported: the Java fails to load its configuration class.
        ["editionPE"] = ["editionPE: !XPathException Configuration edition PE is not available in Saxon-HE"],
    };

    // The XML parsers' messages differ (System.Xml's aren't Xerces's): only that it's one counts.
    private static string ParserMessage(string line)
    {
        var i = line.IndexOf("Error reported by XML parser", StringComparison.Ordinal);
        return i < 0 ? line : line.Substring(0, line.IndexOf(": ", StringComparison.Ordinal)) + ": parser error";
    }

    // Another test's answer, under this test's name.
    private static IEnumerable<string> Block(List<string> expected, string from, string name)
    {
        var start = expected.FindIndex(l => l.StartsWith(from + ": ", StringComparison.Ordinal));
        yield return name + expected[start].Substring(from.Length);
        for (var i = start + 1; i < expected.Count && expected[i].StartsWith("  ", StringComparison.Ordinal); i++)
        {
            yield return expected[i];
        }
    }

    [Fact]
    public void ItReadsConfigurationFilesAsTheJavaDoes()
    {
        var expected = Expected();
        var actual = RunAll();
        // Replace each test the port answers differently (its first line and its dump).
        var adjusted = new List<string>();
        for (var i = 0; i < expected.Count; i++)
        {
            if (!expected[i].StartsWith("  ", StringComparison.Ordinal) &&
                PortAnswers.TryGetValue(expected[i].Substring(0, expected[i].IndexOf(':')), out var answer))
            {
                adjusted.AddRange(answer[0].StartsWith("=", StringComparison.Ordinal) ? Block(expected, answer[0].Substring(1), expected[i].Substring(0, expected[i].IndexOf(':'))) : answer);
                while (i + 1 < expected.Count && expected[i + 1].StartsWith("  ", StringComparison.Ordinal))
                {
                    i++;
                }
                continue;
            }
            adjusted.Add(expected[i]);
        }
        Assert.Equal(adjusted.Select(ParserMessage), actual.Select(ParserMessage));
    }
}
