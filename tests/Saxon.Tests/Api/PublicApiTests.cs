// New in the port: checks the rule for the public API (ARCHITECTURE.md, "Public API"), which the
// Java, where every class is public, hasn't got.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Reflection;
using Sagain.Api;

namespace Sagain.Tests.Api;

/// <summary>
/// The public API is <c>Sagain.Api</c> and the five types its signatures use, and none of its
/// members gives or takes a type of the engine's.
/// </summary>
public class PublicApiTests
{
    private static readonly Assembly Library = typeof(Processor).Assembly;

    private static readonly string[] OutsideSaxonApi =
    [
        "Sagain.Lib.Logger",
        "Sagain.Lib.Source",
        "Sagain.Lib.StreamSource",
        "Sagain.Numerics.BigDecimal",
        "Sagain.Numerics.RoundingMode",
    ];

    [Fact]
    public void EveryPublicTypeIsInSaxonApiOrIsOneOfTheFiveItUses()
    {
        var outside = Library.GetExportedTypes()
            .Where(t => t.Namespace != "Sagain.Api" && t.Namespace?.StartsWith("Sagain.Api.", StringComparison.Ordinal) != true)
            .Select(t => t.FullName!)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(OutsideSaxonApi, outside);
    }

    [Fact]
    public void TheEngineIsNotPublic()
    {
        foreach (var name in new[]
                 {
                     "Sagain.Configuration", "Sagain.Controller", "Sagain.Expr.Expression", "Sagain.Om.INodeInfo",
                     "Sagain.Om.NamePool", "Sagain.Event.IReceiver", "Sagain.Style.StyleElement", "Sagain.Lib.ITraceListener",
                 })
        {
            var type = Library.GetType(name);
            Assert.NotNull(type);
            Assert.False(type.IsVisible, name);
        }
    }

    [Fact]
    public void ADestinationThatIsNotTheLibrarysIsRefused()
    {
        var processor = new Processor(false);
        var node = processor.NewDocumentBuilder().Build(new StringReader("<a/>"));
        var e = Assert.Throws<ArgumentException>(() => processor.WriteXdmValue(node, new ForeignDestination()));
        Assert.Contains("isn't a destination of this library", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADestinationOfTheLibraryCanBeDerivedFrom()
    {
        var processor = new Processor(false);
        var node = processor.NewDocumentBuilder().Build(new StringReader("<a/>"));
        var destination = new CountingDestination();
        processor.WriteXdmValue(node, destination);
        Assert.Equal(1, destination.Closed);
        Assert.Equal("a", destination.XdmNode!.Children().First().NodeName!.LocalName);
    }

    private sealed class ForeignDestination : IDestination
    {
        public Uri? DestinationBaseUri { get; set; }

        public void OnClose(Action listener)
        {
        }

        public void CloseAndNotify()
        {
        }

        public void Close()
        {
        }
    }

    private sealed class CountingDestination : XdmDestination
    {
        public int Closed { get; private set; }

        public override void Close()
        {
            Closed++;
            base.Close();
        }
    }
}
