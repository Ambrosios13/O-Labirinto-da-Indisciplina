using System;
using Godot;

namespace Labirinto;

/// <summary>Material brilhante simples para projéteis e efeitos dos bosses.</summary>
internal static class Glow
{
    public static StandardMaterial3D Of(Color color, float alpha = 1, bool additive = false) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = color with { A = alpha },
        Transparency = alpha < 1 || additive ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };
}

/// <summary>Projétil que voa (com ou sem gravidade) e acerta o jogador ou a parede.</summary>
public partial class Projectile : Node3D
{
    public Player Player { get; init; } = null!;
    public Vector3 Velocity { get; set; }
    public float Gravity { get; init; }
    public float Radius { get; init; } = 0.35f;
    public float Damage { get; init; } = 20;
    public bool Unblockable { get; init; }
    public float Life { get; set; } = 5;
    public Color Color { get; init; } = Colors.White;
    public Mesh? Shape { get; init; }
    public float Spin { get; init; } = 8;
    /// <summary>Chamado onde ele cai ou bate (poça de ácido, por exemplo).</summary>
    public Action<Vector3>? Landed { get; init; }

    public override void _Ready()
    {
        AddChild(new MeshInstance3D
        {
            Mesh = Shape ?? new SphereMesh { Radius = Radius, Height = Radius * 2, RadialSegments = 12, Rings = 6 },
            MaterialOverride = Shape == null ? Glow.Of(Color) : null,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        AddChild(new OmniLight3D { LightColor = Color, OmniRange = 3, LightEnergy = 0.8f });
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if ((Life -= dt) <= 0) { QueueFree(); return; }
        Velocity += Vector3.Down * Gravity * dt;
        var from = GlobalPosition;
        var to = from + Velocity * dt;
        RotateObjectLocal(Vector3.Up, Spin * dt);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, Player.WorldLayer));
        if (hit.Count > 0)
        {
            var at = (Vector3)hit["position"];
            Effects.Burst(GetParent(), at, Color, 10, 3);
            Landed?.Invoke(at);
            QueueFree();
            return;
        }
        GlobalPosition = to;
        var chest = Player.GlobalPosition + Vector3.Up * 1.1f;
        if (chest.DistanceTo(to) < Radius + 0.45f)
        {
            Player.ReceiveHit(Damage, to - Velocity.Normalized() * 2, Unblockable);
            Effects.Burst(GetParent(), to, Color, 14, 4);
            QueueFree();
        }
    }
}

/// <summary>Marca no chão que explode depois de um tempo: o "deixa para depois" do Adiador, as moedas do Colecionador.</summary>
public partial class DelayedBlast : Node3D
{
    public Player Player { get; init; } = null!;
    public float Radius { get; init; } = 2.5f;
    public float Delay { get; init; } = 1.5f;
    public float Damage { get; init; } = 24;
    public Color Color { get; init; } = new("ffb040");
    /// <summary>Algo que cai do alto no fim (moeda), só visual.</summary>
    public Mesh? Falling { get; init; }
    private Telegraph _mark = null!;
    private MeshInstance3D? _falling;
    private float _time;

    public override void _Ready()
    {
        _mark = new Telegraph();
        AddChild(_mark);
        _mark.ShowSector(Radius, 360);
        if (Falling != null) AddChild(_falling = new MeshInstance3D { Mesh = Falling, Position = new Vector3(0, 12, 0), Scale = Vector3.One * 1.6f });
    }

    public override void _PhysicsProcess(double delta)
    {
        _time += (float)delta;
        _mark.SetProgress(_time / Delay);
        if (_falling != null)
        {
            float fall = Mathf.Clamp((_time - Delay + 0.45f) / 0.45f, 0, 1);
            _falling.Position = new Vector3(0, 12 * (1 - fall * fall) + 0.3f, 0);
            _falling.RotateY((float)delta * 9);
        }
        if (_time < Delay) return;
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up * 0.3f, Color, 30, 6);
        Sfx.Play(GetParent(), "slam", GlobalPosition, -2);
        var offset = (Player.GlobalPosition - GlobalPosition) with { Y = 0 };
        if (offset.Length() <= Radius) Player.ReceiveHit(Damage, GlobalPosition, true);
        QueueFree();
    }
}

/// <summary>Área que fere aos poucos e/ou deixa lento enquanto o jogador pisa nela.</summary>
public partial class Puddle : Node3D
{
    public Player Player { get; init; } = null!;
    public float Radius { get; init; } = 2.4f;
    public float Duration { get; init; } = 6;
    public float DamagePerSecond { get; init; }
    public float SlowTo { get; init; } = 0.55f;
    public Color Color { get; init; } = new("9ad040");
    /// <summary>Nuvem (bocejo) em vez de poça: fica mais alta e mais transparente.</summary>
    public bool Cloud { get; init; }
    private float _time;
    private StandardMaterial3D _material = null!;

    public override void _Ready()
    {
        _material = Glow.Of(Color, Cloud ? 0.16f : 0.5f, Cloud);
        AddChild(new MeshInstance3D
        {
            Mesh = Cloud
                ? new SphereMesh { Radius = Radius, Height = Radius * 0.9f, RadialSegments = 24, Rings = 8 }
                : new CylinderMesh { TopRadius = Radius, BottomRadius = Radius, Height = 0.04f, RadialSegments = 28 },
            MaterialOverride = _material,
            Position = new Vector3(0, Cloud ? Radius * 0.25f : 0.03f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        float fade = Mathf.Clamp(Mathf.Min(_time / 0.3f, (Duration - _time) / 0.6f), 0, 1);
        _material.AlbedoColor = _material.AlbedoColor with { A = (Cloud ? 0.16f : 0.5f) * fade };
        if (_time >= Duration) { QueueFree(); return; }
        var offset = (Player.GlobalPosition - GlobalPosition) with { Y = 0 };
        if (offset.Length() > Radius) return;
        Player.Slow(SlowTo);
        if (DamagePerSecond > 0) Player.Drain(DamagePerSecond * dt);
    }
}

/// <summary>Anel que se expande pelo chão: atravesse rolando (a invulnerabilidade do rolamento protege).</summary>
public partial class Shockwave : Node3D
{
    public Player Player { get; init; } = null!;
    public float Speed { get; init; } = 9;
    public float MaxRadius { get; init; } = 30;
    public float Damage { get; init; } = 26;
    public Color Color { get; init; } = new("a8b8ff");
    private float _radius = 0.5f;
    private bool _hit;
    private MeshInstance3D _ring = null!;
    private StandardMaterial3D _material = null!;

    public override void _Ready()
    {
        _material = Glow.Of(Color, 0.85f, true);
        AddChild(_ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.92f, OuterRadius = 1, Rings = 64, RingSegments = 6 },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        _radius += Speed * (float)delta;
        _ring.Scale = new Vector3(_radius, 6, _radius);
        _ring.Position = new Vector3(0, 0.25f, 0);
        _material.AlbedoColor = _material.AlbedoColor with { A = 0.85f * (1 - _radius / MaxRadius) };
        if (_radius >= MaxRadius) { QueueFree(); return; }
        if (_hit) return;
        float distance = ((Player.GlobalPosition - GlobalPosition) with { Y = 0 }).Length();
        if (Mathf.Abs(distance - _radius) < 0.7f && Player.ReceiveHit(Damage, GlobalPosition, true) != Combat.HitOutcome.Dodged) _hit = true;
    }
}
