using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using Civitas.Application.Presentation;
using NUnit.Framework;

namespace Civitas.Architecture.Tests;

[TestFixture]
internal sealed class ApplicationLayerBoundaryTests
{
    private static readonly string[] ForbiddenReferencePrefixes =
    [
        "GodotSharp",
        "Godot",
        "MonoGame",
        "Myra",
        "Civitas.Client",
        "Microsoft.Xna",
    ];

    private static readonly string[] ExpectedProjectReferences =
    [
        @"..\Civitas.Core\Civitas.Core.csproj",
    ];

    [Test]
    public void CivitasApplicationAssemblyReferencesContainZeroEngineUiOrClientDependencies()
    {
        Assembly applicationAssembly = typeof(CampaignLedgerPresenter).Assembly;
        AssemblyName[] referencedAssemblies = applicationAssembly.GetReferencedAssemblies();

        string[] violations =
        [
            .. referencedAssemblies
                .Select(static asm => asm.Name ?? string.Empty)
                .Where(static name => ForbiddenReferencePrefixes.Any(
                    prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))),
        ];

        Assert.That(violations, Is.Empty);
    }

    [Test]
    public void CivitasApplicationAssemblyReferencesOnlySystemAndCivitasCore()
    {
        Assembly applicationAssembly = typeof(CampaignLedgerPresenter).Assembly;
        AssemblyName[] referencedAssemblies = applicationAssembly.GetReferencedAssemblies();

        using (Assert.EnterMultipleScope())
        {
            foreach (AssemblyName asm in referencedAssemblies)
            {
                string assemblyName = asm.Name ?? string.Empty;
                bool isAllowed =
                    assemblyName.StartsWith("System.", StringComparison.Ordinal) ||
                    string.Equals(assemblyName, "Civitas.Core", StringComparison.Ordinal);
                Assert.That(
                    isAllowed,
                    Is.True,
                    $"Unexpected dependency '{assemblyName}' in Civitas.Application.");
            }
        }
    }

    [Test]
    public void CivitasApplicationProjectManifestReferencesOnlyCivitasCoreAndZeroPackages()
    {
        string repositoryRoot = LocateRepositoryRoot();
        string appProjectPath = Path.Combine(repositoryRoot, "src", "Civitas.Application", "Civitas.Application.csproj");

        Assert.That(File.Exists(appProjectPath), Is.True, $"Expected Civitas.Application.csproj at '{appProjectPath}'.");

        var readerSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };

        using FileStream stream = File.OpenRead(appProjectPath);
        using XmlReader reader = XmlReader.Create(stream, readerSettings);
        XDocument projectDocument = XDocument.Load(reader);

        XElement[] packageReferences =
        [
            .. projectDocument
                .Descendants()
                .Where(static element => string.Equals(element.Name.LocalName, "PackageReference", StringComparison.Ordinal)),
        ];

        string[] projectReferences =
        [
            .. projectDocument
                .Descendants()
                .Where(static element => string.Equals(element.Name.LocalName, "ProjectReference", StringComparison.Ordinal))
                .Select(static element => element.Attribute("Include")?.Value ?? string.Empty),
        ];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(packageReferences, Is.Empty);
            Assert.That(projectReferences, Is.EqualTo(ExpectedProjectReferences));
            Assert.That(projectDocument.Root?.Attribute("Sdk")?.Value, Is.EqualTo("Microsoft.NET.Sdk"));
        }
    }

    [Test]
    public void CivitasApplicationSourceFilesContainNoGodotUsingDirectives()
    {
        string repositoryRoot = LocateRepositoryRoot();
        string appSourceDir = Path.Combine(repositoryRoot, "src", "Civitas.Application");

        string[] sourceFiles =
        [
            .. Directory.EnumerateFiles(appSourceDir, "*.cs", SearchOption.AllDirectories)
                .Where(static path =>
                    !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                    !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)),
        ];

        Assert.That(sourceFiles, Is.Not.Empty);

        var violations = new List<string>();
        foreach (string file in sourceFiles)
        {
            foreach (string line in File.ReadLines(file))
            {
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("using Godot", StringComparison.Ordinal) ||
                    trimmed.Contains("Godot.", StringComparison.Ordinal))
                {
                    violations.Add($"{Path.GetRelativePath(repositoryRoot, file)}: {trimmed}");
                }
            }
        }

        Assert.That(violations, Is.Empty);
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
