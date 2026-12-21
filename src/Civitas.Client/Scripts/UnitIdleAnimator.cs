using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum UnitIdleMotionKind
{
    InfantryBreathe = 0,
    WagonIdle = 1,
    NavalHeave = 2,
    VehicleIdle = 3,
    SpaceFloat = 4,
    AirHover = 5,
}

/// <summary>
/// Drives subtle, zero-allocation frame-by-frame miniature life animations (breathing/sway,
/// wagon suspension rock, naval carrier heave, tank idle hum, and orbital float/roll)
/// on the visual body child of unit nodes while keeping grounding contact shadows fixed.
/// </summary>
internal sealed class UnitIdleAnimator
{
    internal readonly record struct AnimatedUnitEntry(
        Node3D VisualNode,
        Vector3 BasePosition,
        Vector3 BaseRotation,
        Vector3 BaseScale,
        UnitIdleMotionKind Motion,
        float PhaseOffset);

    private readonly List<AnimatedUnitEntry> _planetUnits = [];
    private readonly List<AnimatedUnitEntry> _starSystemUnits = [];
    private readonly List<AnimatedUnitEntry> _galaxyUnits = [];

    internal sealed class PlanetUnitSnapshot
    {
        internal List<AnimatedUnitEntry> Entries { get; } = [];
    }

    public void ClearPlanet() => _planetUnits.Clear();

    public PlanetUnitSnapshot CapturePlanetUnits()
    {
        var snapshot = new PlanetUnitSnapshot();
        snapshot.Entries.AddRange(_planetUnits);
        return snapshot;
    }

    public void RestorePlanetUnits(PlanetUnitSnapshot? snapshot)
    {
        _planetUnits.Clear();
        if (snapshot is not null)
        {
            _planetUnits.AddRange(snapshot.Entries);
        }
    }

    public void ClearStarSystem() => _starSystemUnits.Clear();

    public void ClearGalaxy() => _galaxyUnits.Clear();

    public void ClearAll()
    {
        _planetUnits.Clear();
        _starSystemUnits.Clear();
        _galaxyUnits.Clear();
    }

    public void RegisterUnit(
        Node3D visualNode,
        MapScale scale,
        UnitIdleMotionKind motion,
        float phaseOffset)
    {
        ArgumentNullException.ThrowIfNull(visualNode);

        var entry = new AnimatedUnitEntry(
            visualNode,
            visualNode.Position,
            visualNode.Rotation,
            visualNode.Scale,
            motion,
            phaseOffset);

        switch (scale)
        {
            case MapScale.Planet:
                _planetUnits.Add(entry);
                break;
            case MapScale.StarSystem:
                _starSystemUnits.Add(entry);
                break;
            case MapScale.Galaxy:
                _galaxyUnits.Add(entry);
                break;
        }
    }

    public void Update(double elapsedSeconds, MapScale activeScale)
    {
        List<AnimatedUnitEntry>? entries = activeScale switch
        {
            MapScale.Planet => _planetUnits,
            MapScale.StarSystem => _starSystemUnits,
            MapScale.Galaxy => _galaxyUnits,
            _ => null,
        };

        if (entries is null || entries.Count == 0)
        {
            return;
        }

        float t = (float)(elapsedSeconds % 3600.0);
        for (int i = 0; i < entries.Count; i++)
        {
            AnimatedUnitEntry entry = entries[i];
            if (!GodotObject.IsInstanceValid(entry.VisualNode))
            {
                continue;
            }

            ApplyMotion(in entry, t);
        }
    }

    private static void ApplyMotion(in AnimatedUnitEntry entry, float t)
    {
        float p = entry.PhaseOffset;
        switch (entry.Motion)
        {
            case UnitIdleMotionKind.InfantryBreathe:
                {
                    float breath = MathF.Sin((t * 1.95f) + p);
                    float sway = MathF.Sin((t * 1.05f) + (p * 1.37f));
                    entry.VisualNode.Position = entry.BasePosition + new Vector3(0.0f, breath * 0.005f, 0.0f);
                    entry.VisualNode.Rotation = entry.BaseRotation + new Vector3(0.0f, sway * 0.036f, breath * 0.014f);
                    entry.VisualNode.Scale = new Vector3(
                        entry.BaseScale.X,
                        entry.BaseScale.Y * (1.0f + (breath * 0.016f)),
                        entry.BaseScale.Z);
                    break;
                }

            case UnitIdleMotionKind.WagonIdle:
                {
                    float rock = MathF.Sin((t * 1.35f) + p);
                    float bob = MathF.Sin((t * 2.70f) + p);
                    entry.VisualNode.Position = entry.BasePosition + new Vector3(0.0f, MathF.Abs(bob) * 0.004f, 0.0f);
                    entry.VisualNode.Rotation = entry.BaseRotation + new Vector3(0.0f, rock * 0.016f, rock * 0.018f);
                    break;
                }

            case UnitIdleMotionKind.NavalHeave:
                {
                    float heave = MathF.Sin((t * 1.25f) + p);
                    float roll = MathF.Sin((t * 0.95f) + (p * 1.4f));
                    float pitch = MathF.Cos((t * 1.10f) + (p * 0.8f));
                    entry.VisualNode.Position = entry.BasePosition + new Vector3(0.0f, heave * 0.009f, 0.0f);
                    entry.VisualNode.Rotation = entry.BaseRotation + new Vector3(roll * 0.026f, 0.0f, pitch * 0.018f);
                    break;
                }

            case UnitIdleMotionKind.VehicleIdle:
                {
                    float hum = MathF.Sin((t * 5.20f) + p);
                    float rock = MathF.Sin((t * 1.40f) + p);
                    entry.VisualNode.Position = entry.BasePosition + new Vector3(0.0f, hum * 0.0022f, 0.0f);
                    entry.VisualNode.Rotation = entry.BaseRotation + new Vector3(0.0f, 0.0f, rock * 0.008f);
                    break;
                }

            case UnitIdleMotionKind.SpaceFloat:
                {
                    float bob = MathF.Sin((t * 1.65f) + p);
                    float roll = MathF.Sin((t * 1.15f) + (p * 1.3f));
                    float yaw = MathF.Cos((t * 0.85f) + p);
                    entry.VisualNode.Position = entry.BasePosition + new Vector3(0.0f, bob * 0.022f, 0.0f);
                    entry.VisualNode.Rotation = entry.BaseRotation + new Vector3(roll * 0.032f, yaw * 0.045f, roll * 0.048f);
                    break;
                }

            case UnitIdleMotionKind.AirHover:
                {
                    float bob = MathF.Sin((t * 1.85f) + p);
                    float bank = MathF.Sin((t * 1.10f) + (p * 1.25f));
                    float pitch = MathF.Cos((t * 0.95f) + (p * 0.7f));
                    entry.VisualNode.Position = entry.BasePosition + new Vector3(0.0f, bob * 0.028f, 0.0f);
                    entry.VisualNode.Rotation = entry.BaseRotation + new Vector3(pitch * 0.035f, bank * 0.024f, bank * 0.052f);
                    break;
                }
        }
    }
}
