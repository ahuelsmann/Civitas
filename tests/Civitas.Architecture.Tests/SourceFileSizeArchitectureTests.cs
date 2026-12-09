using NUnit.Framework;

namespace Civitas.Architecture.Tests;

[TestFixture]
internal sealed class SourceFileSizeArchitectureTests
{
    public const int MaxSourceFileLines = 700;

    [Test]
    public void AllProductionSourceFilesUnderSrcRemainAtOrBelowMaximumLineLimit()
    {
        string repositoryRoot = LocateRepositoryRoot();
        string srcRoot = Path.Combine(repositoryRoot, "src");
        Assert.That(Directory.Exists(srcRoot), Is.True, $"Expected src directory at '{srcRoot}'.");

        string[] sourceFiles =
        [
            .. Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
                .Where(static path =>
                    !IsGeneratedOrBuildArtifactPath(path))
                .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase),
        ];

        Assert.That(sourceFiles, Is.Not.Empty);

        var layerPresence = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var violations = new List<string>();

        foreach (string file in sourceFiles)
        {
            string relative = Path.GetRelativePath(repositoryRoot, file);
            string topProject = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[1];
            layerPresence.Add(topProject);

            int lineCount = File.ReadAllLines(file).Length;
            if (lineCount > MaxSourceFileLines)
            {
                violations.Add($"{relative} has {lineCount} lines (limit: {MaxSourceFileLines}).");
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(layerPresence, Does.Contain("Civitas.Core"));
            Assert.That(layerPresence, Does.Contain("Civitas.Application"));
            Assert.That(layerPresence, Does.Contain("Civitas.Client"));
            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }
    }

    private static bool IsGeneratedOrBuildArtifactPath(string path)
    {
        string sep = Path.DirectorySeparatorChar.ToString();
        return path.Contains($"{sep}obj{sep}", StringComparison.OrdinalIgnoreCase) ||
               path.Contains($"{sep}bin{sep}", StringComparison.OrdinalIgnoreCase) ||
               path.Contains($"{sep}.godot{sep}", StringComparison.OrdinalIgnoreCase);
    }

    private static string LocateRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Civitas.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate Civitas.slnx walking upward from '{AppContext.BaseDirectory}'.");
    }
}
