using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NUnit.Framework;

namespace Civitas.Architecture.Tests;

[TestFixture]
internal sealed class ReleaseBoundaryArchitectureTests
{
    [Test]
    public void CivitasClientAssemblyMatchesBuildConfigurationDeveloperToolsBoundary()
    {
        string repositoryRoot = LocateRepositoryRoot();
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string clientDllPath = Path.Combine(
            repositoryRoot,
            "src",
            "Civitas.Client",
            ".godot",
            "mono",
            "temp",
            "bin",
            configuration,
            "Civitas.Client.dll");

        Assert.That(File.Exists(clientDllPath), Is.True, $"Expected Civitas.Client.dll at '{clientDllPath}'.");

        using FileStream stream = File.OpenRead(clientDllPath);
        using var peReader = new PEReader(stream);
        MetadataReader metadata = peReader.GetMetadataReader();

        var typeNames = new HashSet<string>(StringComparer.Ordinal);
        var hudFieldNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (TypeDefinitionHandle typeHandle in metadata.TypeDefinitions)
        {
            TypeDefinition typeDef = metadata.GetTypeDefinition(typeHandle);
            string typeName = metadata.GetString(typeDef.Name);
            string typeNamespace = metadata.GetString(typeDef.Namespace);
            string fullName = string.IsNullOrEmpty(typeNamespace) ? typeName : $"{typeNamespace}.{typeName}";
            typeNames.Add(fullName);

            if (string.Equals(fullName, "Civitas.Client.CommandLedgerHud", StringComparison.Ordinal))
            {
                foreach (FieldDefinitionHandle fieldHandle in typeDef.GetFields())
                {
                    FieldDefinition fieldDef = metadata.GetFieldDefinition(fieldHandle);
                    hudFieldNames.Add(metadata.GetString(fieldDef.Name));
                }
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(typeNames, Does.Contain("Civitas.Client.CommandLedgerHud"));
            Assert.That(hudFieldNames, Is.Not.Empty);
            Assert.That(hudFieldNames, Does.Not.Contain("_seedLabel"));
            Assert.That(hudFieldNames, Does.Not.Contain("_newSeedButton"));
            Assert.That(hudFieldNames, Does.Not.Contain("_fogToggleButton"));
            Assert.That(hudFieldNames, Does.Not.Contain("_figureToolboxToggleButton"));

#if DEBUG
            Assert.That(typeNames, Does.Contain("Civitas.Client.DeveloperToolsOverlay"));
            Assert.That(typeNames, Does.Contain("Civitas.Client.FigureToolboxOverlay"));
            Assert.That(hudFieldNames, Does.Contain("_devToolsButton"));
#else
            Assert.That(typeNames, Does.Not.Contain("Civitas.Client.DeveloperToolsOverlay"));
            Assert.That(typeNames, Does.Not.Contain("Civitas.Client.FigureToolboxOverlay"));
            Assert.That(hudFieldNames, Does.Not.Contain("_devToolsButton"));
#endif
        }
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
