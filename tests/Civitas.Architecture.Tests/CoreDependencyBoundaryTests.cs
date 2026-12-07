using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using Civitas.Core.World;
using Xunit;

namespace Civitas.Architecture.Tests;

public sealed class CoreDependencyBoundaryTests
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

    [Fact]
    public void CivitasCoreAssemblyReferencesContainZeroEngineUiOrClientDependencies()
    {
        Assembly coreAssembly = typeof(HexCoord).Assembly;
        AssemblyName[] referencedAssemblies = coreAssembly.GetReferencedAssemblies();

        string[] violations =
        [
            .. referencedAssemblies
                .Select(static asm => asm.Name ?? string.Empty)
                .Where(static name => ForbiddenReferencePrefixes.Any(
                    prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))),
        ];

        Assert.Empty(violations);
    }

    [Fact]
    public void CivitasCoreAssemblyReferencesOnlyFrameworkBaseLibraries()
    {
        Assembly coreAssembly = typeof(HexCoord).Assembly;
        AssemblyName[] referencedAssemblies = coreAssembly.GetReferencedAssemblies();

        Assert.All(
            referencedAssemblies,
            static asm => Assert.StartsWith("System.", asm.Name ?? string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public void CivitasCoreProjectManifestDeclaresZeroPackageOrProjectReferences()
    {
        string repositoryRoot = LocateRepositoryRoot();
        string coreProjectPath = Path.Combine(repositoryRoot, "src", "Civitas.Core", "Civitas.Core.csproj");

        Assert.True(File.Exists(coreProjectPath), $"Expected Civitas.Core.csproj at '{coreProjectPath}'.");

        var readerSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };

        using FileStream stream = File.OpenRead(coreProjectPath);
        using XmlReader reader = XmlReader.Create(stream, readerSettings);
        XDocument projectDocument = XDocument.Load(reader);

        XElement[] packageReferences =
        [
            .. projectDocument
                .Descendants()
                .Where(static element => string.Equals(element.Name.LocalName, "PackageReference", StringComparison.Ordinal)),
        ];

        XElement[] projectReferences =
        [
            .. projectDocument
                .Descendants()
                .Where(static element => string.Equals(element.Name.LocalName, "ProjectReference", StringComparison.Ordinal)),
        ];

        Assert.Empty(packageReferences);
        Assert.Empty(projectReferences);

        string? sdkAttribute = projectDocument.Root?.Attribute("Sdk")?.Value;
        Assert.Equal("Microsoft.NET.Sdk", sdkAttribute);

        string directoryBuildPropsPath = Path.Combine(repositoryRoot, "Directory.Build.props");
        if (File.Exists(directoryBuildPropsPath))
        {
            using FileStream propsStream = File.OpenRead(directoryBuildPropsPath);
            using XmlReader propsReader = XmlReader.Create(propsStream, readerSettings);
            XDocument propsDocument = XDocument.Load(propsReader);

            Assert.DoesNotContain(propsDocument.Descendants(), static e => string.Equals(e.Name.LocalName, "PackageReference", StringComparison.Ordinal));
            Assert.DoesNotContain(propsDocument.Descendants(), static e => string.Equals(e.Name.LocalName, "ProjectReference", StringComparison.Ordinal));
        }
    }

    private static string LocateRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            string solutionPath = Path.Combine(current.FullName, "Civitas.slnx");
            if (File.Exists(solutionPath))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate Civitas.slnx walking upward from '{AppContext.BaseDirectory}'.");
    }
}
