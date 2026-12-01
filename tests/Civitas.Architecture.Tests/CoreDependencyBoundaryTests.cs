using System.Reflection;
using Civitas.Core.World;
using Xunit;

namespace Civitas.Architecture.Tests;

public sealed class CoreDependencyBoundaryTests
{
    private static readonly string[] ForbiddenReferencePrefixes =
    [
        "MonoGame",
        "Myra",
        "Civitas.Client",
        "Microsoft.Xna",
    ];

    [Fact]
    public void CivitasCore_AssemblyReferences_ContainZeroEngineUiOrClientDependencies()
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
    public void CivitasCore_AssemblyReferences_OnlyFrameworkBaseLibraries()
    {
        Assembly coreAssembly = typeof(HexCoord).Assembly;
        AssemblyName[] referencedAssemblies = coreAssembly.GetReferencedAssemblies();

        Assert.All(
            referencedAssemblies,
            static asm => Assert.StartsWith("System.", asm.Name ?? string.Empty, StringComparison.Ordinal));
    }
}
