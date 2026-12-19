// New in the port: tests of CatalogResourceResolver and the catalog lookups behind it
// (Sagain.Lib.Catalog). Each expected answer was checked with Saxon's Java CatalogResourceResolver
// (xmlresolver 6.1.0) resolving the same request with the same catalogs and files, apart from the
// Java bug the port doesn't keep (SAXON-BUGS.md 117). The command line's -catalog option is
// tested by CommandLineReferenceTests.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Lib;
using Sagain.Lib.Catalog;

namespace Sagain.Tests.Catalogs;

public sealed class CatalogResourceResolverTests : IDisposable
{
    private const string Catalog = """
<catalog xmlns="urn:oasis:names:tc:entity:xmlns:xml:catalog" xmlns:rddl="http://www.rddl.org/">
  <uri name="http://example.com/style.xsl" uri="t/style.xsl"/>
  <uri name="http://example.com/ns" rddl:nature="http://www.w3.org/2001/XMLSchema" uri="t/schema.xsd"/>
  <uri name="http://example.com/ns" uri="t/ns.xml"/>
  <public publicId="-//Example//DTD  Doc//EN" uri="t/public.dtd"/>
  <system systemId="http://example.com/dtd/doc.dtd" uri="t/system.dtd"/>
  <rewriteSystem systemIdStartString="http://example.com/rw/" rewritePrefix="t/"/>
  <systemSuffix systemIdSuffix="/suffix.dtd" uri="t/suffix.dtd"/>
  <delegatePublic publicIdStartString="-//Delegated//" catalog="sub/delegate.xml"/>
  <delegateSystem systemIdStartString="http://delegated.example.com/" catalog="sub/delegate.xml"/>
  <group prefer="system">
    <public publicId="-//Example//DTD System Preferred//EN" uri="t/public.dtd"/>
  </group>
  <doctype name="mydoc" uri="t/doctype.dtd"/>
  <entity name="myent" uri="t/entity.ent"/>
  <uri name="local.xml" uri="t/ns.xml"/>
</catalog>
""";

    private const string Delegate = """
<catalog xmlns="urn:oasis:names:tc:entity:xmlns:xml:catalog">
  <public publicId="-//Delegated//DTD One//EN" uri="../t/delegated.dtd"/>
  <system systemId="http://delegated.example.com/one.dtd" uri="../t/delegated.dtd"/>
</catalog>
""";

    private static readonly string[] Targets =
        ["style.xsl", "schema.xsd", "ns.xml", "public.dtd", "system.dtd", "x.dtd", "suffix.dtd", "delegated.dtd",
         "doctype.dtd", "entity.ent"];

    private readonly string _dir;

    // Saxon writes file:/tmp/x/ where System.Uri writes file:///tmp/x/.
    private readonly string _saxonDir;

    private readonly CatalogResourceResolver _resolver = new();

    public CatalogResourceResolverTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "saxon-catalog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_dir, "t"));
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        File.WriteAllText(Path.Combine(_dir, "catalog.xml"), Catalog);
        File.WriteAllText(Path.Combine(_dir, "sub", "delegate.xml"), Delegate);
        foreach (var target in Targets)
        {
            File.WriteAllText(Path.Combine(_dir, "t", target), "<!-- " + target + " -->");
        }
        var dirUri = new Uri(_dir + Path.DirectorySeparatorChar).AbsoluteUri;
        _saxonDir = "file:/" + new Uri(dirUri).AbsolutePath.TrimStart('/');
        _resolver.SetFeature(ResolverFeatures.CatalogFiles, [dirUri + "catalog.xml"]);
    }

    public void Dispose() => Directory.Delete(_dir, true);

    [Theory]
    [InlineData("uriXslt", ResourceRequest.XsltNature, "http://example.com/style.xsl", null, null, null, "t/style.xsl")]
    [InlineData("uriHttps", ResourceRequest.XsltNature, "https://example.com/style.xsl", null, null, null, "t/style.xsl")]
    [InlineData("uriAnyNature", null, "http://example.com/style.xsl", null, null, null, "t/style.xsl")]
    [InlineData("nsSchema", ResourceRequest.XsdNature, "http://example.com/ns", null, null, null, "t/schema.xsd")]
    [InlineData("nsXml", ResourceRequest.XmlNature, "http://example.com/ns", null, null, null, "t/ns.xml")]
    [InlineData("nsAny", null, "http://example.com/ns", null, null, null, "t/schema.xsd")]
    [InlineData("relativeUri", ResourceRequest.XmlNature, "local.xml", "file:/nowhere/in.xml", null, null, "t/ns.xml")]
    [InlineData("entityPublic", ResourceRequest.ExternalEntityNature, "file:/nowhere/doc.dtd", null, "-//Example//DTD Doc//EN", null, "t/public.dtd")]
    [InlineData("entityPublicSpaces", ResourceRequest.ExternalEntityNature, "file:/nowhere/doc.dtd", null, "  -//Example//DTD   Doc//EN ", null, "t/public.dtd")]
    [InlineData("entitySystem", ResourceRequest.ExternalEntityNature, "http://example.com/dtd/doc.dtd", null, null, null, "t/system.dtd")]
    [InlineData("entityUrn", ResourceRequest.ExternalEntityNature, "urn:publicid:-:Example:DTD+Doc:EN", null, null, null, "t/public.dtd")]
    [InlineData("entityRewrite", ResourceRequest.ExternalEntityNature, "http://example.com/rw/x.dtd", null, null, null, "t/x.dtd")]
    [InlineData("entitySuffix", ResourceRequest.ExternalEntityNature, "http://example.com/a/b/suffix.dtd", null, null, null, "t/suffix.dtd")]
    [InlineData("entityDelegatePublic", ResourceRequest.ExternalEntityNature, "file:/nowhere/one.dtd", null, "-//Delegated//DTD One//EN", null, "t/delegated.dtd")]
    [InlineData("entityDelegateSystem", ResourceRequest.ExternalEntityNature, "http://delegated.example.com/one.dtd", null, null, null, "t/delegated.dtd")]
    [InlineData("entityPreferSystem", ResourceRequest.ExternalEntityNature, "file:/nowhere/p.dtd", null, "-//Example//DTD System Preferred//EN", null, null)]
    [InlineData("entityPreferSystemNoSystem", ResourceRequest.ExternalEntityNature, null, null, "-//Example//DTD System Preferred//EN", null, "t/public.dtd")]
    [InlineData("entityName", ResourceRequest.ExternalEntityNature, "file:/nowhere/e.ent", null, null, "myent", "t/entity.ent")]
    [InlineData("entityUriForSystem", ResourceRequest.ExternalEntityNature, "http://example.com/style.xsl", null, null, null, "t/style.xsl")]
    [InlineData("unmapped", ResourceRequest.XmlNature, "file:/nowhere/unmapped.xml", null, null, null, null)]
    [InlineData("dtdDoctype", ResourceRequest.DtdNature, "file:/nowhere/x.dtd", null, null, "mydoc", "t/doctype.dtd")]
    [InlineData("dtdPublic", ResourceRequest.DtdNature, "file:/nowhere/x.dtd", null, "-//Example//DTD Doc//EN", null, "t/public.dtd")]
    public void ResolvesAsTheJavaDoes(string name, string? nature, string? uri, string? baseUri, string? publicId,
        string? entityName, string? expected)
    {
        var request = new ResourceRequest
        {
            Nature = nature,
            Uri = uri,
            BaseUri = baseUri,
            PublicId = publicId,
            EntityName = entityName,
        };
        var source = _resolver.Resolve(request);
        Assert.True((expected is null ? null : _saxonDir + expected) == source?.SystemId, name + ": " + source?.SystemId);
        (source as StreamSource)?.Stream?.Dispose();
    }

    [Fact]
    public void ResolvesNothingWithoutCatalogs()
    {
        var source = new CatalogResourceResolver().Resolve(new ResourceRequest { Uri = "http://example.com/style.xsl" });
        Assert.Null(source);
    }

    // (The Java adds the catalog of the xmlresolver-data jar on its class path to the list it
    // gives; the port has no such catalog: ARCHITECTURE.md, "lib: catalogs".)
    [Fact]
    public void KeepsCatalogFilesAsTheJavaDoes()
    {
        var resolver = new CatalogResourceResolver();
        resolver.SetFeature(ResolverFeatures.CatalogFiles, ["a.xml", " ", "a.xml", "b c.xml", "é.xml"]);
        Assert.Equal(["a.xml", "b%20c.xml", "%C3%A9.xml"], resolver.GetFeature(ResolverFeatures.CatalogFiles)!);
    }

    [Fact]
    public void ReportsADocumentThatIsNotACatalog()
    {
        var bad = Path.Combine(_dir, "bad.xml");
        File.WriteAllText(bad, "<notacatalog/>");
        var log = new StringWriter();
        var manager = new CatalogManager { Logger = new StandardLogger(log) };
        manager.SetFeature(ResolverFeatures.CatalogFiles, [new Uri(bad).AbsoluteUri]);
        Assert.Null(manager.LookupUri("http://example.com/style.xsl"));
        Assert.Equal("Catalog document is not an XML Catalog (ignored): notacatalog", log.ToString().Trim());
    }

    [Fact]
    public void IgnoresAMissingCatalog()
    {
        var log = new StringWriter();
        var manager = new CatalogManager { Logger = new StandardLogger(log) };
        manager.SetFeature(ResolverFeatures.CatalogFiles,
            [new Uri(Path.Combine(_dir, "nope.xml")).AbsoluteUri, new Uri(Path.Combine(_dir, "catalog.xml")).AbsoluteUri]);
        Assert.Equal(_saxonDir + "t/style.xsl", manager.LookupUri("http://example.com/style.xsl"));
        Assert.Equal("", log.ToString());
    }
}
