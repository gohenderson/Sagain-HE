// New in the port: checks reading configuration files (trans/ConfigurationReader) where
// ConfigurationReaderReferenceTests can't: through the API, and the Java bug the port doesn't keep
// for catalog files.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;
using Sagain.Lib;
using Sagain.Lib.Catalog;
using Sagain.Trans;

namespace Sagain.Tests.Trans;

public class ConfigurationReaderTests
{
    private static MemoryStream Xml(string s) => new MemoryStream(Encoding.UTF8.GetBytes(s));

    [Fact]
    public void AProcessorReadsAConfigurationFile()
    {
        var processor = new Processor(Xml(
            "<configuration xmlns='http://saxon.sf.net/ns/configuration' label='api'>" +
            "<global lineNumbering='true'/><xquery defaultElementNamespace='urn:e'/></configuration>"),
            new Uri("file:///config/c.xml"));
        Assert.Equal("api", processor.Implementation.Label);
        Assert.Same(processor, processor.Implementation.Processor);
        Assert.True(processor.Implementation.LineNumbering);
        Assert.Equal("urn:e", processor.Implementation.GetConfigurationProperty(Lib.FeatureKeys.XqueryDefaultElementNamespace)?.ToString());
        var result = processor.NewXQueryCompiler().Compile("<a/>").Load().EvaluateSingle() as XdmNode;
        Assert.Equal("urn:e", result!.NodeName!.Uri.ToString());
    }

    [Fact]
    public void AnInvalidFileIsASaxonApiException()
    {
        var e = Assert.Throws<SaxonApiException>(() => new Processor(Xml(
            "<configuration xmlns='http://saxon.sf.net/ns/configuration'><global timing='often'/></configuration>")));
        Assert.StartsWith("Invalid configuration property global/@timing", e.Message);
    }

    [Fact]
    public void ABaseConfigurationSharesItsNamePool()
    {
        var baseConfig = new Configuration();
        var config = Configuration.ReadConfiguration(
            new StreamSource(Xml("<configuration xmlns='http://saxon.sf.net/ns/configuration'/>"), "file:/c.xml"), baseConfig);
        Assert.NotSame(baseConfig, config);
        Assert.Same(baseConfig.NamePool, config.NamePool);
        Assert.Same(baseConfig.DocumentNumberAllocator, config.DocumentNumberAllocator);
        Assert.True(config.IsCompatible(baseConfig));
    }

    // Java bug 141: after allowedProtocols, the Java drops the catalog files.
    [Fact]
    public void CatalogFilesSurviveAllowedProtocols()
    {
        var config = Configuration.ReadConfiguration(new StreamSource(Xml(
            "<configuration xmlns='http://saxon.sf.net/ns/configuration'><global allowedProtocols='file'/>" +
            "<resources><catalogFile>cat.xml</catalogFile></resources></configuration>"), "file:/config/c.xml"));
        var restricted = Assert.IsType<ProtocolRestrictor.RestrictedResourceResolver>(config.ResourceResolver);
        var catalog = Assert.IsType<CatalogResourceResolver>(restricted.Next);
        Assert.Equal(["file:/config/cat.xml"], catalog.GetFeature(ResolverFeatures.CatalogFiles)!);
        Assert.Equal("file", config.ProtocolRestrictor.ToString());
    }

    [Fact]
    public void CatalogFilesBeforeAllowedProtocolsStayToo()
    {
        var config = Configuration.ReadConfiguration(new StreamSource(Xml(
            "<configuration xmlns='http://saxon.sf.net/ns/configuration'>" +
            "<resources><catalogFile>cat.xml</catalogFile></resources><global allowedProtocols='file'/></configuration>"),
            "file:/config/c.xml"));
        var restricted = Assert.IsType<ProtocolRestrictor.RestrictedResourceResolver>(config.ResourceResolver);
        Assert.IsType<CatalogResourceResolver>(restricted.Next);
    }
}
