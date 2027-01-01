using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class ResourceTileVisualCoverageTests
{
    private static string FindRepoRoot()
    {
        string? dir = TestContext.CurrentContext.TestDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "src", "Civitas.Rendering.Godot", "scripts", "layers", "ProceduralPlanetTerrainGenerator.gd")))
            {
                return dir;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert.Fail("Could not locate Civitas repository root containing ProceduralPlanetTerrainGenerator.gd.");
        return string.Empty;
    }

    [Test]
    public void EveryGeneratorResourceHasAnExplicitVisibleHandlerInMiniatureWorldPropsLayer()
    {
        string root = FindRepoRoot();
        string genPath = Path.Combine(root, "src", "Civitas.Rendering.Godot", "scripts", "layers", "ProceduralPlanetTerrainGenerator.gd");
        string propsPath = Path.Combine(root, "src", "Civitas.Rendering.Godot", "scripts", "layers", "MiniatureWorldPropsLayer.gd");

        string genText = File.ReadAllText(genPath);
        string propsText = File.ReadAllText(propsPath);

        // Extract every resource ID assigned in world_res, mars_res, and moon/europa/titan res_pool arrays
        var generatorResources = new HashSet<string>(StringComparer.Ordinal);

        // 1. world_res (Earth) and mars_res (Mars) resource placement arrays
        foreach (string arrayName in new[] { "world_res", "mars_res" })
        {
            Match arrMatch = Regex.Match(genText, $@"var\s+{arrayName}\s*:=\s*\[(.*?)\n\t\]", RegexOptions.Singleline);
            Assert.That(arrMatch.Success, Is.True, $"Expected {arrayName} array in ProceduralPlanetTerrainGenerator.gd");
            foreach (Match m in Regex.Matches(arrMatch.Groups[1].Value, @"\[\s*-?\d+(?:\.\d+)?\s*,\s*-?\d+(?:\.\d+)?\s*,\s*""([a-zA-Z0-9_]+)"""))
            {
                generatorResources.Add(m.Groups[1].Value);
            }
        }

        // 2. Moon / Europa / Titan res_pool lists
        Match poolStart = Regex.Match(genText, @"res_pool[^=]*=\s*\((.*?)\)", RegexOptions.Singleline);
        Assert.That(poolStart.Success, Is.True, "Expected res_pool definition in ProceduralPlanetTerrainGenerator.gd");
        foreach (Match m in Regex.Matches(poolStart.Groups[1].Value, @"""([a-zA-Z0-9_]+)"""))
        {
            string val = m.Groups[1].Value;
            if (val is not ("europa" or "titan"))
            {
                generatorResources.Add(val);
            }
        }

        Assert.That(generatorResources.Count, Is.GreaterThanOrEqualTo(25), "Expected at least 25 distinct generator resource IDs.");

        // Extract the body of _populate_tile_resource() from MiniatureWorldPropsLayer.gd
        int fnIdx = propsText.IndexOf("func _populate_tile_resource(", StringComparison.Ordinal);
        Assert.That(fnIdx, Is.GreaterThan(0), "Expected func _populate_tile_resource in MiniatureWorldPropsLayer.gd");
        int nextFnIdx = propsText.IndexOf("\nfunc ", fnIdx + 1, StringComparison.Ordinal);
        string fnBody = nextFnIdx > fnIdx ? propsText.Substring(fnIdx, nextFnIdx - fnIdx) : propsText.Substring(fnIdx);

        // Regression guard: _populate_tile_resource must NOT silently skip real resources in its initial guard!
        Match firstIf = Regex.Match(fnBody, @"if\s+res\s*==\s*""none""[^\n]*");
        Assert.That(firstIf.Success, Is.True);
        Assert.That(firstIf.Value, Does.Not.Contain("\"marble\""));
        Assert.That(firstIf.Value, Does.Not.Contain("\"wine\""));
        Assert.That(firstIf.Value, Does.Not.Contain("\"wildWheat\""));

        // Verify EVERY generator resource ID is explicitly handled inside _populate_tile_resource()
        var missing = new List<string>();
        foreach (string resId in generatorResources.OrderBy(static s => s, StringComparer.Ordinal))
        {
            string quoted = $"\"{resId}\"";
            if (!fnBody.Contains(quoted, StringComparison.Ordinal))
            {
                missing.Add(resId);
            }
        }

        Assert.That(missing, Is.Empty, "The following generator resources have NO visible handler in _populate_tile_resource(): " + string.Join(", ", missing));
    }
}
