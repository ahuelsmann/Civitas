using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Architecture.Tests;

[TestFixture]
internal sealed class CoreDependencyBoundaryTests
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

    [Test]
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

        Assert.That(violations, Is.Empty);
    }

    [Test]
    public void CivitasCoreAssemblyReferencesOnlyFrameworkBaseLibraries()
    {
        Assembly coreAssembly = typeof(HexCoord).Assembly;
        AssemblyName[] referencedAssemblies = coreAssembly.GetReferencedAssemblies();

        using (Assert.EnterMultipleScope())
        {
            foreach (AssemblyName asm in referencedAssemblies)
            {
                string assemblyName = asm.Name ?? string.Empty;
                Assert.That(
                    assemblyName.StartsWith("System.", StringComparison.Ordinal),
                    Is.True,
                    $"Unexpected non-System dependency '{assemblyName}'.");
            }
        }
    }

    [Test]
    public void CivitasCoreProjectManifestDeclaresZeroPackageOrProjectReferences()
    {
        string repositoryRoot = LocateRepositoryRoot();
        string coreProjectPath = Path.Combine(repositoryRoot, "src", "Civitas.Core", "Civitas.Core.csproj");

        Assert.That(File.Exists(coreProjectPath), Is.True, $"Expected Civitas.Core.csproj at '{coreProjectPath}'.");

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

        using (Assert.EnterMultipleScope())
        {
            Assert.That(packageReferences, Is.Empty);
            Assert.That(projectReferences, Is.Empty);

            string? sdkAttribute = projectDocument.Root?.Attribute("Sdk")?.Value;
            Assert.That(sdkAttribute, Is.EqualTo("Microsoft.NET.Sdk"));

            string directoryBuildPropsPath = Path.Combine(repositoryRoot, "Directory.Build.props");
            if (File.Exists(directoryBuildPropsPath))
            {
                using FileStream propsStream = File.OpenRead(directoryBuildPropsPath);
                using XmlReader propsReader = XmlReader.Create(propsStream, readerSettings);
                XDocument propsDocument = XDocument.Load(propsReader);

                XElement[] propsPackageReferences =
                [
                    .. propsDocument
                        .Descendants()
                        .Where(static e => string.Equals(e.Name.LocalName, "PackageReference", StringComparison.Ordinal)),
                ];

                XElement[] propsProjectReferences =
                [
                    .. propsDocument
                        .Descendants()
                        .Where(static e => string.Equals(e.Name.LocalName, "ProjectReference", StringComparison.Ordinal)),
                ];

                Assert.That(propsPackageReferences, Is.Empty);
                Assert.That(propsProjectReferences, Is.Empty);
            }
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
