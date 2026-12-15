using System.Globalization;
using Civitas.Core.Units;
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
        var body = new MeshInstance3D
        {
            Name = $"{nodeName}_Body",
            Mesh = UnitFigureMeshBuilder.GetUnitMesh(unit.Kind, isPlayerUnit),
            Position = new Vector3(0.0f, hoverOffsetY, 0.0f),
            Rotation = new Vector3(0.0f, yaw, 0.0f),
            ExtraCullMargin = isAirUnit ? 0.25f : 0.0f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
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
            UnitKind.Settler => UnitIdleMotionKind.WagonIdle,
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
}
