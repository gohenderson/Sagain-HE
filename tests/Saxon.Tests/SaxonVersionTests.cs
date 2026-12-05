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
        Assert.Equal(new DateOnly(2026, 10, 15), SaxonVersion.ReleaseDate);
        Assert.Equal(new DateOnly(2026, 5, 28), SaxonVersion.MajorReleaseDate);
    }

    /// <summary>The values come from the Java source in java/, which the port follows.</summary>
    [Fact]
    public void ItMatchesTheJavaSource()
    {
        var java = File.ReadAllText(Path.Combine(RepoRoot(), "java/src/main/java/net/sf/saxon/Version.java"));
        Assert.Contains("MAJOR_VERSION = 13;", java);
        Assert.Contains("MINOR_VERSION = 1;", java);
        Assert.Contains("BUILD = 0x9d0b60c;", java);
        Assert.Contains("MAJOR_RELEASE_DATE = \"2026-05-28\";", java);
        Assert.Contains("MINOR_RELEASE_DATE = \"2026-10-15\";", java);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Saxon.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("Can't find the repository root.");
    }
}
