using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>
/// O Espelho (a Vaidade). Em fase de reflexo, devolve os golpes ao jogador: espere passar.
/// Varre a arena com um feixe de luz, solta estilhaços em anel e corta de perto.
/// </summary>
public partial class Espelho : Boss
{
    protected override BossBody Body { get; } = new("espelho", 1.45f, new Vector3(0, 1.3f, 0), new Vector3(0.6f, 1.15f, 0), 0.25f, 0.85f, 3.4f, new Color("e8f0ff"));
    protected override float Speed => 4;
    protected override float KeepDistance => 3.2f;
    private float _reflecting, _sinceReflect;
    private MeshInstance3D _beam = null!;
    private static readonly StandardMaterial3D Shine = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        AlbedoColor = new Color(0.75f, 0.85f, 1, 0.45f),
    };

    /// <summary>Refletindo agora (o goblin avisa).</summary>
    public bool Reflecting => _reflecting > 0;

    protected override void Build()
    {
        _beam = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(1.4f, 0.6f, Bosses.Beam.Reach) },
            Position = new Vector3(0, 1.8f, -Bosses.Beam.Reach / 2),
            MaterialOverride = Glow.Of(new Color("d8e8ff"), 0.8f, true),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_beam);
    }

    protected override BossAttack? Choose(float distance, float roll)
    {
        if (_sinceReflect > 7 && roll < (Enraged ? 0.35f : 0.25f)) return Bosses.Reflect;
        if (distance < 4.2f) return roll < 0.6f ? Bosses.MirrorCut : Bosses.Shards;
        return roll < 0.5f ? Bosses.Beam : Bosses.Shards;
    }

    protected override void Prepare()
    {
        if (Attack == Bosses.Beam) Telegraph.ShowLane(2.4f, Attack.Reach);
        else if (Attack == Bosses.Shards) Telegraph.ShowSector(3, 360);
        else if (Attack == Bosses.MirrorCut) base.Prepare();
    }

    protected override void Release()
    {
        if (Attack == Bosses.Reflect)
        {
            _reflecting = Enraged ? 4 : 3;
            _sinceReflect = 0;
            Sfx.Play(Arena, "parry", GlobalPosition, 4);
        }
        else if (Attack == Bosses.Shards)
        {
            int count = Enraged ? 16 : 10;
            float offset = Random.Randf();
            for (int i = 0; i < count; i++)
                Add(new Projectile
                {
                    Player = Player,
                    Position = GlobalPosition + Vector3.Up * 1.6f,
                    Velocity = Vector3.Forward.Rotated(Vector3.Up, (i + offset) * Mathf.Tau / count) * 12,
                    Radius = 0.28f,
                    Damage = Attack.Damage,
                    Color = new Color("e0f0ff"),
                    Shape = new PrismMesh { Size = new Vector3(0.25f, 0.6f, 0.08f) },
                    Spin = 14,
                });
            Sfx.Play(Arena, "clang", GlobalPosition, 4);
        }
        else if (Attack == Bosses.Beam) Sfx.Play(Arena, "roar", GlobalPosition, 0);
    }

    protected override void Act(float dt, ref Vector3 move)
    {
        if (Attack == Bosses.MirrorCut) { Strike(); return; }
        if (Attack != Bosses.Beam) return;
        // O feixe varre de um lado para o outro; quem estiver nele leva o golpe (uma vez).
        float sweep = Mathf.DegToRad(Attack.ArcDegrees / 2) * Mathf.Lerp(-1, 1, T / Attack.Active);
        _beam.Visible = true;
        _beam.Rotation = new Vector3(0, sweep, 0);
        _beam.Position = new Vector3(Mathf.Sin(-sweep) * Attack.Reach / 2, 1.8f, -Mathf.Cos(sweep) * Attack.Reach / 2);
        var direction = Forward.Rotated(Vector3.Up, sweep);
        float along = ToPlayer.Dot(direction), across = (ToPlayer - direction * along).Length();
        if (!Struck && along > 0 && along < Attack.Reach && across < 1.2f)
        {
            Struck = true;
            Player.ReceiveHit(Attack.Damage, GlobalPosition, true);
        }
        if (T >= Attack.Active - 0.02f) _beam.Visible = false;
    }

    protected override float Absorb(float damage)
    {
        if (_reflecting <= 0) return damage;
        // Vaidade: o golpe volta para quem bateu.
        Player.ReceiveHit(Mathf.Min(damage * 0.6f, 30), GlobalPosition, true);
        Effects.Burst(Arena, GlobalPosition + Vector3.Up * 2, new Color("ffffff"), 30, 6);
        Sfx.Play(Arena, "clang", GlobalPosition, 6);
        return 0;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _sinceReflect += dt;
        _reflecting -= dt;
        var overlay = _reflecting > 0 ? Shine : null;
        foreach (var node in Model.FindChildren("*", nameof(MeshInstance3D), true, false))
            if (((MeshInstance3D)node).MaterialOverlay != overlay && (overlay != null || ((MeshInstance3D)node).MaterialOverlay == Shine))
                ((MeshInstance3D)node).MaterialOverlay = overlay;
    }

    protected override void Cleanup()
    {
        _reflecting = 0;
        if (_beam != null) _beam.Visible = false;
    }

    protected override void Pose(ref BossPose pose, float progress)
    {
        if (_reflecting > 0) { pose.ArmLeft = pose.ArmRight = 1.6f; pose.Spread = -0.5f; pose.Head = -0.2f; }
        if (Attack == Bosses.Beam && State is Phase.Windup or Phase.Active) { pose.ArmLeft = pose.ArmRight = 1.55f; pose.Spread = 0; pose.Lean = -0.15f; }
        if (Attack == Bosses.MirrorCut && State == Phase.Active) { pose.ArmRight = 1.6f; pose.Twist = Mathf.Lerp(1, -1, progress); pose.Sharpness = 45; }
        pose.Lean -= 0.08f; // postura altiva
    }
}
