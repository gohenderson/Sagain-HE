// New in the port: finds files in the repository for tests that read them (the Java source,
// reference answers).

namespace Sagain.Tests;

internal static class TestFiles
{
    /// <summary>The repository's root folder (the one holding Saxon.slnx).</summary>
    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Saxon.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("Can't find the repository root.");
    }
}
