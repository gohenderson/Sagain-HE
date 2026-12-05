namespace Saxon.Tests;

/// <summary>The port names itself as the Java original's 13.1 does (on the C# platform).</summary>
public class SaxonVersionTests
{
    [Fact]
    public void ItIsSaxonHE131()
    {
        Assert.Equal("13.1", SaxonVersion.ProductVersion);
        Assert.Equal("HE 13.1", SaxonVersion.ProductVariantAndVersion("HE"));
        Assert.Equal(new[] { 13, 1, 0x9d0b60c }, SaxonVersion.StructuredVersionNumber);
        Assert.Equal("SaxonCS-HE 13.1 from Saxonica", SaxonVersion.ProductTitle);
        Assert.Equal(new DateTime(2026, 10, 15), SaxonVersion.ReleaseDate);
        Assert.Equal(new DateTime(2026, 5, 28), SaxonVersion.MajorReleaseDate);
    }

    /// <summary>The values come from the Java source in java/, which the port follows.</summary>
    [Fact]
    public void ItMatchesTheJavaSource()
    {
        var java = File.ReadAllText(Path.Combine(TestFiles.RepoRoot(), "java/src/main/java/net/sf/saxon/Version.java"));
        Assert.Contains("MAJOR_VERSION = 13;", java);
        Assert.Contains("MINOR_VERSION = 1;", java);
        Assert.Contains("BUILD = 0x9d0b60c;", java);
        Assert.Contains("MAJOR_RELEASE_DATE = \"2026-05-28\";", java);
        Assert.Contains("MINOR_RELEASE_DATE = \"2026-10-15\";", java);
    }
}
