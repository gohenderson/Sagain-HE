// New in the port: checks the members of Configuration ported to close the port report's gap
// against Saxon-HE's own Java. tools/reference/ConfigurationReference.java asks the Java the same
// questions and wrote its answers to ConfigurationReference.expected.txt; this asks the port and
// expects the same answers, apart from the differences named below.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type.GNode;
using IXmlProcessingError = Sagain.Api.IXmlProcessingError;

namespace Sagain.Tests;

public class ConfigurationTests
{
    // As Java's String.valueOf.
    private static string JavaString(object? value) => value switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "null",
    };

    // Java's names for the exceptions the port throws, so the answers compare.
    private static string JavaName(Exception e) => e switch
    {
        ArgumentException => "IllegalArgumentException",
        NotSupportedException => "UnsupportedOperationException",
        _ => e.GetType().Name,
    };

    private static void Show(List<string> output, string name, Func<object?> body)
    {
        string result;
        try
        {
            result = JavaString(body());
        }
        catch (Exception e)
        {
            result = "!" + JavaName(e) + " " + e.Message;
        }
        output.Add(name + ": " + result);
    }

    private sealed class CountingReporter : IErrorReporter
    {
        public int Count { get; private set; }

        public void Report(IXmlProcessingError error) => Count++;
    }

    private static List<string> RunAll()
    {
        var output = new List<string>();
        Show(output, "newConfiguration.edition", () => Configuration.NewConfiguration().EditionCode);
        Show(output, "newLicensedConfiguration.edition", () => Configuration.NewLicensedConfiguration().EditionCode);
        Show(output, "label.default", () => new Configuration().Label);
        Show(output, "label.set", () => new Configuration { Label = "main" }.Label);
        Show(output, "processor.default", () => new Configuration().Processor);
        foreach (var f in new[] { 1, 2, 4, 8 })
        {
            Show(output, "isLicensedFeature." + f, () => new Configuration().IsLicensedFeature(f));
        }
        Show(output, "requireProfessionalLicense", () =>
        {
            new Configuration().RequireProfessionalLicense("XQuery Update");
            return "ok";
        });
        Show(output, "xmlVersion.default", () => new Configuration().XmlVersion);
        Show(output, "xmlVersion.feature10", () =>
        {
            var c = new Configuration();
            c.SetConfigurationProperty(Feature.XmlVersion, "1.0");
            return c.XmlVersion;
        });
        Show(output, "mapSpecVersion", () => new Configuration().MapSpecVersion);
        Show(output, "permittedOptimizerOptions", () => new Configuration().PermittedOptimizerOptions);
        Show(output, "optimizationLevel.all", () =>
        {
            var c = new Configuration();
            c.SetConfigurationProperty(Feature.OptimizationLevel, "lvmtgjxs");
            return c.OptimizerOptions;
        });
        Show(output, "isStreamabilityEnabled", () => new Configuration().IsStreamabilityEnabled);
        Show(output, "isExtensionElementAvailable", () =>
            new Configuration().IsExtensionElementAvailable(new StructuredQName("saxon", NamespaceUri.Saxon, "while")));
        Show(output, "vendorFunctionSet", () => new Configuration().VendorFunctionSet.GetType().Name);
        Show(output, "schemaValidationMode.default", () => new Configuration().SchemaValidationMode);
        Show(output, "schemaValidationMode.feature", () =>
        {
            var c = new Configuration();
            c.SetConfigurationProperty(Feature.SchemaValidationMode, "lax");
            return c.SchemaValidationMode;
        });
        Show(output, "schemaValidationMode.set", () =>
        {
            var c = new Configuration { SchemaValidationMode = 1 };
            return c.GetConfigurationProperty(Feature.SchemaValidationMode);
        });
        Show(output, "validation.default", () => new Configuration().IsValidation);
        Show(output, "validation.false", () => new Configuration { IsValidation = false }.IsValidation);
        Show(output, "xIncludeAware.default", () => new Configuration().IsXIncludeAware);
        Show(output, "xIncludeAware.false", () =>
            new Configuration { IsXIncludeAware = false }.GetConfigurationProperty(Feature.Xinclude));
        Show(output, "stripsAll.default", () => new Configuration().IsStripsAllWhiteSpace);
        Show(output, "stripsAll.all", () =>
        {
            var c = new Configuration();
            c.SetConfigurationProperty(Feature.StripWhitespace, "all");
            return c.IsStripsAllWhiteSpace;
        });
        Show(output, "stripsAll.ignorable", () =>
        {
            var c = new Configuration();
            c.SetConfigurationProperty(Feature.StripWhitespace, "ignorable");
            return c.IsStripsAllWhiteSpace;
        });
        Show(output, "setBooleanProperty.feature", () =>
        {
            var c = new Configuration();
            c.SetBooleanProperty(Feature.Timing, true);
            return c.GetBooleanProperty(Feature.Timing);
        });
        Show(output, "setBooleanProperty.name", () =>
        {
            var c = new Configuration();
            c.SetBooleanProperty(FeatureKeys.StableUnparsedText, true);
            return c.GetBooleanProperty(Feature.StableUnparsedText);
        });
        Show(output, "setBooleanProperty.notBoolean", () =>
        {
            new Configuration().SetBooleanProperty(FeatureKeys.DefaultCollation, true);
            return "ok";
        });
        Show(output, "setParameterizedURIResolver", () =>
        {
            var c = new Configuration();
#pragma warning disable CS0618 // The obsolete member is what's tested
            c.SetParameterizedUriResolver();
#pragma warning restore CS0618
            return c.GetBooleanProperty(Feature.RecognizeUriQueryParameters);
        });
        Show(output, "moduleURIResolver.default", () => new Configuration().ModuleUriResolver);
        Show(output, "moduleURIResolver.set", () =>
        {
            var c = new Configuration();
            var r = new StandardModuleUriResolver(c);
            c.ModuleUriResolver = r;
            return ReferenceEquals(c.ModuleUriResolver, r) && ReferenceEquals(c.DefaultStaticQueryContext.ModuleUriResolver, r);
        });
        Show(output, "reportFatalError", () =>
        {
            var reporter = new CountingReporter();
            var c = new Configuration { ErrorReporterFactory = _ => reporter };
            var e = new XPathException("oops", "FOER0000");
            c.ReportFatalError(e);
            c.ReportFatalError(e);
            return reporter.Count + " " + JavaString(e.HasBeenReported);
        });
        Show(output, "allowedProtocols.default", () => new Configuration().GetConfigurationProperty(Feature.AllowedProtocols));
        foreach (var rule in new[] { "file,http", "#none", "" })
        {
            Show(output, "allowedProtocols.set." + rule, () =>
            {
                var c = new Configuration();
                c.SetConfigurationProperty(Feature.AllowedProtocols, rule);
                return "[" + c.GetConfigurationProperty(Feature.AllowedProtocols) + "] [" + c.ProtocolRestrictor + "]";
            });
        }
        string[] rules = ["all", " all ", "", "file", "file, http", "http,  https,", "HTTP", "jar:file", "jar:FILE", "jar:", "file,,http"];
        string[] uris = ["file:/a/b.xml", "http://example.com/x", "https://example.com/x", "HTTP://example.com/x",
            "jar:file:/a.zip!/b.xml", "jar:http://example.com/a.zip!/b", "urn:x", "rel/b.xml", ""];
        foreach (var rule in rules)
        {
            foreach (var uri in uris)
            {
                Show(output, "protocolRestrictor[" + rule + "].test(" + uri + ")", () => new ProtocolRestrictor(rule).Test(uri));
            }
        }
        Show(output, "protocolRestrictor.badUri", () => new ProtocolRestrictor("file").Test("a b"));
        foreach (var uri in new[] { "http://example.com/x.xml", "jar:file:/no/such.zip!/b.xml", "a b" })
        {
            Show(output, "resourceResolver.file(" + uri + ")", () =>
            {
                var c = new Configuration();
                c.SetConfigurationProperty(Feature.AllowedProtocols, "file");
                return c.ResourceResolver!.Resolve(new ResourceRequest { Uri = uri, Nature = ResourceRequest.XmlNature });
            });
            Show(output, "directResourceResolver.file(" + uri + ")", () =>
            {
                var c = new Configuration();
                c.SetConfigurationProperty(Feature.AllowedProtocols, "file");
                return new DirectResourceResolver(c).Resolve(new ResourceRequest { Uri = uri, Nature = ResourceRequest.XmlNature });
            });
        }
        foreach (var expr in new[] { "doc('http://example.com/x.xml')", "unparsed-text('http://example.com/x.txt')",
                     "collection('http://example.com/c')", "doc-available('http://example.com/x.xml')" })
        {
            Show(output, "xpath.allowedProtocols.file(" + expr + ")", () =>
            {
                var c = new Configuration();
                c.SetConfigurationProperty(Feature.AllowedProtocols, "file");
                try
                {
                    return new Sagain.Api.Processor(c).NewXPathCompiler().Evaluate(expr, null).ToString();
                }
                catch (Exception e)
                {
                    return "error: " + e.Message;
                }
            });
        }
        return output;
    }

    // Java bug 137 (SAXON-BUGS.md): a "jar:<scheme>" rule throws NullPointerException for a URI
    // with no scheme; the port refuses it.
    private static string WithoutJavaBugs(string line) =>
        line.StartsWith("protocolRestrictor[jar:", StringComparison.Ordinal) && line.Contains("!NullPointerException")
            ? line.Substring(0, line.IndexOf(": !NullPointerException", StringComparison.Ordinal)) + ": false"
            : line;

    [Fact]
    public void ItAnswersAsTheJavaDoes()
    {
        var expected = File.ReadAllLines(Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/ConfigurationReference.expected.txt"))
            .Where(l => l.Length > 0).Select(WithoutJavaBugs).ToList();
        Assert.Equal(expected, RunAll());
    }

    [Fact]
    public void TheProductTitleNamesThePortNotSaxonica()
    {
        // The Java's is "SaxonJ-HE 13.1 from Saxonica"; the port isn't Saxonica's.
        Assert.Equal("Sagain-HE 13.1 (a C# port of Saxon-HE 13.1)", new Configuration().ProductTitle);
        Assert.DoesNotContain("Saxonica", new Configuration().ProductTitle);
    }

    [Fact]
    public void WhatThePortCannotDoThrows()
    {
        var c = new Configuration();
        Assert.Throws<NotSupportedException>(() => c.XmlVersion = Configuration.Xml11);
        Assert.Throws<ArgumentException>(() => c.XmlVersion = 12);
        Assert.Throws<NotSupportedException>(() => c.IsValidation = true);
        Assert.Throws<NotSupportedException>(() => c.IsXIncludeAware = true);
        Assert.Throws<NotSupportedException>(() => c.SetConfigurationProperty(Feature.Xinclude, true));
        Assert.Throws<NotSupportedException>(() => c.SetConfigurationProperty(Feature.XmlVersion, "1.1"));
        Assert.Equal(Configuration.Xml10, c.XmlVersion);
        Assert.False(c.IsXIncludeAware);
    }

    [Fact]
    public void ClassesAreLoadedByTheirDotNetNames()
    {
        var c = new Configuration();
        c.SetModuleUriResolver(typeof(StandardModuleUriResolver).AssemblyQualifiedName!);
        Assert.IsType<StandardModuleUriResolver>(c.ModuleUriResolver);
        Assert.Same(c.ModuleUriResolver, c.DefaultStaticQueryContext.ModuleUriResolver);
        Assert.Throws<ArgumentException>(() => c.SetModuleUriResolver(typeof(object).AssemblyQualifiedName!));
        Assert.Throws<ArgumentException>(() => c.MakeResourceResolver(typeof(object).AssemblyQualifiedName!));
    }

    [Fact]
    public void TheBuiltInExtensionLibrariesStartWithTheVendorFunctions()
    {
        var c = new Configuration();
        var list = c.GetBuiltInExtensionLibraryList(31);
        Assert.Same(c.VendorFunctionSet, list.LibraryList[0]);
        Assert.Same(list, c.GetBuiltInExtensionLibraryList(30));
    }

    [Fact]
    public void TheDefaultTreeModelIsKeptInTheParseOptions()
    {
        var c = new Configuration();
        Assert.Same(TreeModel.TinyTree, c.DefaultTreeModel);
        c.SetConfigurationProperty(Feature.TreeModelName, "linkedTree");
        Assert.Same(TreeModel.LinkedTree, c.ParseOptions.Model);
        Assert.Same(TreeModel.LinkedTree, c.DefaultTreeModel);
        c.DefaultTreeModel = TreeModel.TinyTreeCondensed;
        Assert.Same(TreeModel.TinyTreeCondensed, c.ParseOptions.Model);
    }

    [Fact]
    public void BuildingFromASourceFollowsTheOptions()
    {
        var c = new Configuration();
        var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<a>\n  <b/>\n</a>"));
        var options = new ParseOptions().WithModel(TreeModel.LinkedTree).WithLineNumbering(true)
            .WithSpaceStrippingRule(AllElementsSpaceStrippingRule.Instance);
        var tree = c.BuildDocumentTree(new StreamSource(stream, "urn:a"), options);
        Assert.IsType<Sagain.Tree.Linked.DocumentImpl>(tree.RootNode);
        var a = (INodeInfo)tree.RootNode.IterateChildAxis(NodeKindType.Element).Next()!;
        var b = (INodeInfo)a.IterateChildAxis(null).Next()!;
        Assert.Equal("b", b.LocalPart);
        Assert.Equal(2, b.LineNumber);
        Assert.False(stream.CanRead);

        // As in the Java, a node source is copied into a new tree, never returned as it is.
        var copy = c.BuildDocumentTree(new NodeSource(tree.RootNode), new ParseOptions());
        Assert.NotSame(tree, copy);
        Assert.IsType<Sagain.Tree.Tiny.TinyDocumentImpl>(copy.RootNode);
    }
}
