using Godot;

namespace Civitas.Client.V2.Rendering;

internal enum LivingMotionKindV2
{
    HumanIdle,
    DonkeyIdle,
    SheepGraze,
    UnitCluster,
}

internal sealed class LivingAnimationV2
{
    private sealed class AnimatedActor
    {
        public required Node3D Node { get; init; }
        public required LivingMotionKindV2 Kind { get; init; }
        public required Vector3 BaseLocalPos { get; init; }
        public required Vector3 BaseRotDeg { get; init; }
        public required float Phase { get; init; }
        public bool IsMoving { get; set; }
    }

    private readonly List<AnimatedActor> _actors = [];
    private double _elapsed;

    public void Clear() => _actors.Clear();

    public void Register(Node3D node, LivingMotionKindV2 kind, float phase)
    {
        _actors.Add(new AnimatedActor
        {
            Node = node,
            Kind = kind,
            BaseLocalPos = node.Position,
            BaseRotDeg = node.RotationDegrees,
            Phase = phase,
        });
    }

    public void SetNodeMoving(Node3D node, bool isMoving)
    {
        for (int i = 0; i < _actors.Count; i++)
        {
            if (ReferenceEquals(_actors[i].Node, node))
            {
                _actors[i].IsMoving = isMoving;
            }
        }
    }

    public void Update(double delta)
    {
        _elapsed += delta;
        float t = (float)_elapsed;

        for (int i = _actors.Count - 1; i >= 0; i--)
        {
            AnimatedActor a = _actors[i];
            if (!GodotObject.IsInstanceValid(a.Node))
            {
                _actors.RemoveAt(i);
                continue;
            }

            float p = t + a.Phase;
            switch (a.Kind)
            {
                case LivingMotionKindV2.HumanIdle:
                {
                    float breath = MathF.Sin(p * 2.4f);
                    float sway = MathF.Sin(p * 1.35f) * 2.6f;
                    a.Node.Position = a.BaseLocalPos + new Vector3(0f, MathF.Max(0f, breath) * 0.028f, 0f);
                    a.Node.RotationDegrees = a.BaseRotDeg + new Vector3(breath * 1.4f, sway, MathF.Sin(p * 1.7f) * 1.6f);
                    break;
                }

                case LivingMotionKindV2.DonkeyIdle:
                {
                    float bob = MathF.Sin(p * 1.85f);
                    a.Node.Position = a.BaseLocalPos + new Vector3(0f, MathF.Max(0f, bob) * 0.022f, 0f);
                    a.Node.RotationDegrees = a.BaseRotDeg + new Vector3(bob * 2.2f, MathF.Sin(p * 0.9f) * 3.0f, 0f);
                    break;
                }

                case LivingMotionKindV2.SheepGraze:
                {
                    // Gentle cyclic grazing nod down toward the meadow grass
                    float grazeCycle = MathF.Sin(p * 1.15f);
                    float nod = grazeCycle > 0.25f ? (grazeCycle - 0.25f) * 14.0f : 0f;
                    a.Node.RotationDegrees = a.BaseRotDeg + new Vector3(nod, MathF.Sin(p * 0.65f) * 4.5f, 0f);
                    break;
                }

                case LivingMotionKindV2.UnitCluster:
                {
                    if (a.IsMoving)
                    {
                        float bounce = MathF.Abs(MathF.Sin(p * 9.5f)) * 0.14f;
                        a.Node.RotationDegrees = new Vector3(0f, 0f, MathF.Sin(p * 9.5f) * 3.2f);
                        a.Node.Position = new Vector3(a.Node.Position.X, a.Node.Position.Y + (bounce * 0.08f), a.Node.Position.Z);
                    }
                    else
                    {
                        a.Node.RotationDegrees = Vector3.Zero;
                    }

                    break;
                }
            }
        }
    }
}
