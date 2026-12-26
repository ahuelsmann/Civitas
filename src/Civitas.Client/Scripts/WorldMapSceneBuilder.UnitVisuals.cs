using System.Globalization;
using Civitas.Core.Progression;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    private void AddAnimatedPbrUnitFigure(
        PlanetaryUnitState unit,
        HexCoord visualPos,
        Vector3 unit3DPos,
        bool isPlayerUnit)
    {
        if (_planetDynamicModels is null)
        {
            return;
        }

        string nodeName = string.Create(CultureInfo.InvariantCulture, $"Unit_{unit.Kind}_{unit.Id}_{visualPos.Q}_{visualPos.R}");
        var root = new Node3D
        {
            Name = nodeName,
            Position = unit3DPos,
        };

        float shadowRadius = unit.Kind switch
        {
            UnitKind.Settler => 0.38f,
            UnitKind.ExplorerShip => 0.34f,
            UnitKind.ReconAirship => 0.30f,
            _ => 0.30f,
        };
        bool isAirUnit = unit.Kind == UnitKind.ReconAirship;
        bool isWaterUnit = unit.Kind == UnitKind.ExplorerShip;
        (float shadowYOffset, Vector3? shadowNormal) = isWaterUnit
            ? (0.010f, (Vector3?)null)
            : ComputeTerrainShadowPlacement(unit3DPos, shadowRadius);
        if (isAirUnit)
        {
            shadowYOffset += 0.016f;
        }

        root.AddChild(UnitPbrMaterialLibrary.CreateContactShadowNode($"{nodeName}_Shadow", shadowRadius, shadowYOffset, shadowNormal));

        float yaw = unit.Kind switch
        {
            UnitKind.Warrior => -0.25f,
            UnitKind.SecretAgent => 0.30f,
            UnitKind.SecretPolice => -0.18f,
            UnitKind.BorderGuard => 0.12f,
            UnitKind.RoadBuilder => -0.35f,
            UnitKind.Scout => 0.24f,
            UnitKind.ExplorerShip => 0.42f,
            UnitKind.Envoy => -0.15f,
            UnitKind.ReconAirship => 0.48f,
            _ => -0.22f,
        };

        float hoverOffsetY = isAirUnit ? 0.54f : 0.0f;
        bool isSettlerFamily = ShouldUseSettlerFamilyVisual(unit, isPlayerUnit);
        float slopeLift = isSettlerFamily && !isAirUnit && !isWaterUnit
            ? MathF.Max(0.0f, shadowYOffset - 0.016f) * 0.72f
            : 0.0f;

        Node3D body;
        Node3D? trellisFamily = isSettlerFamily
            ? TrellisHeroDioramaBuilder.TryBuildSettlerFamilyDiorama($"{nodeName}_Body", Session.HasFireTechUnlocked, isPlayerUnit)
            : null;
        if (trellisFamily is not null)
        {
            trellisFamily.Position = new Vector3(0.0f, hoverOffsetY + slopeLift, 0.0f);
            trellisFamily.Rotation = new Vector3(0.0f, yaw, 0.0f);
            body = trellisFamily;
        }
        else
        {
            Mesh unitMesh = isSettlerFamily
                ? SettlerFamilyMeshBuilder.GetMesh(Session.HasFireTechUnlocked, isPlayerUnit)
                : UnitFigureMeshBuilder.GetUnitMesh(unit.Kind, isPlayerUnit);
            body = new MeshInstance3D
            {
                Name = $"{nodeName}_Body",
                Mesh = unitMesh,
                Position = new Vector3(0.0f, hoverOffsetY + slopeLift, 0.0f),
                Rotation = new Vector3(0.0f, yaw, 0.0f),
                ExtraCullMargin = isAirUnit ? 0.25f : 0.0f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
        }
        if (isSettlerFamily && Session.HasFireTechUnlocked)
        {
            body.AddChild(new OmniLight3D
            {
                Name = $"{nodeName}_TorchGlow",
                Position = new Vector3(0.0f, 0.40f, 0.16f),
                LightColor = Color.FromHtml("#FF8C32"),
                LightEnergy = 0.85f,
                OmniRange = 2.05f,
                OmniAttenuation = 1.35f,
                ShadowEnabled = false,
            });
        }

        root.AddChild(body);

        if (isAirUnit)
        {
            EnsureShowcaseRenderResources();
            if (_showcaseAirShadowMesh is not null && _showcaseShadowRingMaterial is not null)
            {
                root.AddChild(new MeshInstance3D
                {
                    Name = $"{nodeName}_GroundRing",
                    Mesh = _showcaseAirShadowMesh,
                    MaterialOverride = _showcaseShadowRingMaterial,
                    Transform = new Transform3D(Basis.Identity, new Vector3(0.0f, shadowYOffset + 0.006f, 0.0f)),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }

        _planetDynamicModels.AddChild(root);

        UnitIdleMotionKind motion = unit.Kind switch
        {
            UnitKind.Settler => isSettlerFamily ? UnitIdleMotionKind.InfantryBreathe : UnitIdleMotionKind.WagonIdle,
            UnitKind.ExplorerShip => UnitIdleMotionKind.NavalHeave,
            UnitKind.ReconAirship => UnitIdleMotionKind.AirHover,
            _ => UnitIdleMotionKind.InfantryBreathe,
        };
        _unitIdleAnimator.RegisterUnit(body, MapScale.Planet, motion, ComputeUnitPhaseOffset(unit.Id, unit.Position));
    }

    private (float YOffset, Vector3? Normal) ComputeTerrainShadowPlacement(Vector3 worldPos, float radius)
    {
        if (_planetTerrainField is null || _isSymbolic2DMode)
        {
            return (0.012f, null);
        }

        float r = MathF.Max(0.08f, radius * 0.72f);
        float hL = _planetTerrainField.SampleSurfaceHeight(worldPos.X - r, worldPos.Z);
        float hR = _planetTerrainField.SampleSurfaceHeight(worldPos.X + r, worldPos.Z);
        float hD = _planetTerrainField.SampleSurfaceHeight(worldPos.X, worldPos.Z - r);
        float hU = _planetTerrainField.SampleSurfaceHeight(worldPos.X, worldPos.Z + r);

        float slopeX = (hR - hL) / (2.0f * r);
        float slopeZ = (hU - hD) / (2.0f * r);
        var normal = new Vector3(-slopeX, 1.0f, -slopeZ).Normalized();

        float overL = hL - (worldPos.Y - (slopeX * r));
        float overR = hR - (worldPos.Y + (slopeX * r));
        float overD = hD - (worldPos.Y - (slopeZ * r));
        float overU = hU - (worldPos.Y + (slopeZ * r));
        float maxOver = MathF.Max(0.0f, MathF.Max(MathF.Max(overL, overR), MathF.Max(overD, overU)));
        return (0.016f + Math.Clamp(maxOver, 0.0f, 0.06f), normal);
    }

    private static float ComputeUnitPhaseOffset(int unitId, HexCoord coord)
    {
        uint hash = unchecked((uint)((unitId * 73856093) ^ (coord.Q * 19349663) ^ (coord.R * 83492791)));
        return (hash & 0xFFu) / 255.0f * MathF.Tau;
    }

    private bool TryAddPlanetUnitGlbModel(
        PlanetaryUnitState unit,
        HexCoord visualPos,
        Vector3 unit3DPos,
        bool isPlayerUnit)
    {
        if (ShouldUseSettlerFamilyVisual(unit, isPlayerUnit))
        {
            return false;
        }

        string? modelKey = unit.Kind switch
        {
            UnitKind.Settler => "settler_wagon",
            UnitKind.Warrior => "warrior",
            UnitKind.SecretAgent => "secret_agent",
            UnitKind.SecretPolice => "secret_police",
            UnitKind.BorderGuard => "border_guard",
            UnitKind.RoadBuilder => "road_builder",
            _ => null,
        };
        if (!TryResolveGlbSpec(modelKey, out (CivitasModelKind ModelKind, UnitIdleMotionKind Motion, float ShadowRadius, float Yaw) glbSpec))
        {
            return false;
        }

        return TryAddAnimatedUnitModel(
            glbSpec.ModelKind,
            string.Create(CultureInfo.InvariantCulture, $"UnitGlb_{unit.Kind}_{unit.Id}_{visualPos.Q}_{visualPos.R}"),
            unit3DPos,
            glbSpec.Motion,
            ComputeUnitPhaseOffset(unit.Id, unit.Position),
            shadowRadius: glbSpec.ShadowRadius,
            yawRadians: glbSpec.Yaw,
            isRivalFaction: !isPlayerUnit);
    }

    private bool TryAddCatalogUnitGlbModel(
        string? modelKey,
        PlanetaryUnitState unit,
        HexCoord visualCoord,
        Vector3 worldPos)
    {
        if (!Session.BodyKind.SupportsTerrestrialSettler() ||
            !TryResolveGlbSpec(modelKey, out (CivitasModelKind Kind, UnitIdleMotionKind Motion, float Shadow, float Yaw) glbSpec))
        {
            return false;
        }

        bool isPlayerUnit = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
        if (string.Equals(modelKey, "settler_wagon", StringComparison.Ordinal) &&
            ShouldUseSettlerFamilyVisual(unit, isPlayerUnit))
        {
            return false;
        }

        return TryAddAnimatedUnitModel(
            glbSpec.Kind,
            $"CatalogUnit_{unit.Id}_{visualCoord.Q}_{visualCoord.R}",
            worldPos,
            glbSpec.Motion,
            ComputeUnitPhaseOffset(unit.Id, unit.Position),
            shadowRadius: glbSpec.Shadow,
            yawRadians: glbSpec.Yaw,
            isRivalFaction: !isPlayerUnit);
    }

    private bool ShouldUseSettlerFamilyVisual(PlanetaryUnitState unit, bool isPlayerUnit) =>
        unit.Kind == UnitKind.Settler &&
        isPlayerUnit &&
        Session.BodyKind == PlanetBodyKind.Terrestrial &&
        PlanetMap.Kind != Civitas.Core.Generation.PlanetKind.AridMars &&
        !Session.HasSpaceEraUnlocked() &&
        !Session.Progression.IsUnlocked(DefaultProgressionCatalog.BronzeWorkingNodeId);

    private void AddUrSiedlungModel(HexCoord visualCoord, Vector3 siteTop)
    {
        if (_planetDynamicModels is null)
        {
            return;
        }

        string nodeName = string.Create(CultureInfo.InvariantCulture, $"UrSiedlung_{visualCoord.Q}_{visualCoord.R}");
        var root = new Node3D
        {
            Name = nodeName,
            Position = siteTop,
        };

        (float shadowYOffset, Vector3? shadowNormal) = ComputeTerrainShadowPlacement(siteTop, 0.44f);
        root.AddChild(UnitPbrMaterialLibrary.CreateContactShadowNode($"{nodeName}_Shadow", 0.44f, shadowYOffset, shadowNormal));

        float slopeLift = MathF.Max(0.0f, shadowYOffset - 0.016f) * 0.72f;
        Node3D? trellisCamp = TrellisHeroDioramaBuilder.TryBuildUrSiedlungDiorama($"{nodeName}_Trellis", Session.HasFireTechUnlocked);
        if (trellisCamp is not null)
        {
            trellisCamp.Position = new Vector3(0.0f, slopeLift, 0.0f);
            root.AddChild(trellisCamp);
        }
        else
        {
            var campMesh = new MeshInstance3D
            {
                Name = $"{nodeName}_Mesh",
                Mesh = UrSiedlungMeshBuilder.GetMesh(Session.HasFireTechUnlocked),
                Position = new Vector3(0.0f, slopeLift, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
            root.AddChild(campMesh);
        }

        if (Session.HasFireTechUnlocked)
        {
            root.AddChild(new OmniLight3D
            {
                Name = $"{nodeName}_CampfireGlow",
                Position = UrSiedlungMeshBuilder.CampfireLocalOffset + new Vector3(0.0f, 0.24f + slopeLift, 0.0f),
                LightColor = Color.FromHtml("#FF8C32"),
                LightEnergy = 1.35f,
                OmniRange = 2.65f,
                OmniAttenuation = 1.35f,
                ShadowEnabled = false,
            });
            root.AddChild(new OmniLight3D
            {
                Name = $"{nodeName}_HutHearthGlow",
                Position = UrSiedlungMeshBuilder.HutDoorLocalOffset + new Vector3(0.0f, 0.14f + slopeLift, 0.0f),
                LightColor = Color.FromHtml("#FF7A24"),
                LightEnergy = 0.55f,
                OmniRange = 0.95f,
                OmniAttenuation = 1.50f,
                ShadowEnabled = false,
            });
        }

        _planetDynamicModels.AddChild(root);
    }

    private void AddTentCampOrFallback(SurfaceTool entityShaded, SurfaceTool entityEmissive, string nodeName, Vector3 siteTop)
    {
        if (TryAddDynamicModel(CivitasModelKind.PioneerCamp, nodeName, siteTop))
        {
            if (!Session.HasFireTechUnlocked && _planetDynamicModels?.GetNodeOrNull(nodeName) is Node3D instance)
            {
                SuppressWarmEmissiveIfUnlit(instance);
            }

            return;
        }

        HexMeshBuilder.AddPioneerCamp(entityShaded, entityEmissive, siteTop, Session.HasFireTechUnlocked);
    }

    private static void SuppressWarmEmissiveIfUnlit(Node node)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            int surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (int i = 0; i < surfaceCount; i++)
            {
                Material? mat = meshInstance.GetSurfaceOverrideMaterial(i) ?? meshInstance.Mesh.SurfaceGetMaterial(i);
                if (mat is BaseMaterial3D baseMat &&
                    baseMat.EmissionEnabled &&
                    baseMat.Emission.R > baseMat.Emission.B)
                {
                    var cooled = (BaseMaterial3D)baseMat.Duplicate(false);
                    cooled.EmissionEnabled = false;
                    cooled.AlbedoColor = Color.FromHtml("#3A3632");
                    meshInstance.SetSurfaceOverrideMaterial(i, cooled);
                }
            }
        }

        foreach (Node child in node.GetChildren())
        {
            SuppressWarmEmissiveIfUnlit(child);
        }
    }

    private static bool TryResolveGlbSpec(
        string? modelKey,
        out (CivitasModelKind Kind, UnitIdleMotionKind Motion, float Shadow, float Yaw) spec)
    {
        (CivitasModelKind Kind, UnitIdleMotionKind Motion, float Shadow, float Yaw)? found = modelKey switch
        {
            "settler_wagon" => (CivitasModelKind.SettlerWagon, UnitIdleMotionKind.WagonIdle, 0.38f, -0.22f),
            "warrior" => (CivitasModelKind.Warrior, UnitIdleMotionKind.InfantryBreathe, 0.32f, -0.25f),
            "secret_agent" => (CivitasModelKind.SecretAgent, UnitIdleMotionKind.InfantryBreathe, 0.30f, 0.30f),
            "secret_police" => (CivitasModelKind.SecretPolice, UnitIdleMotionKind.InfantryBreathe, 0.30f, -0.18f),
            "border_guard" => (CivitasModelKind.BorderGuard, UnitIdleMotionKind.InfantryBreathe, 0.32f, 0.12f),
            "road_builder" => (CivitasModelKind.RoadBuilder, UnitIdleMotionKind.WagonIdle, 0.34f, -0.35f),
            _ => null,
        };
        if (found is { } value)
        {
            spec = value;
            return true;
        }

        spec = default;
        return false;
    }
}
