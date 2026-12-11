using System.Collections.Generic;
using Godot;

namespace Labirinto;

/// <summary>
/// As Máscaras (a Distração). Cria cópias falsas que também atiram; a cópia some num só golpe.
/// Atira máscaras em leque e dá estocadas em linha reta.
/// </summary>
public partial class Mascaras : Boss
{
    protected override BossBody Body { get; } = new("mascaras", 1.2f, new Vector3(0, 1.05f, 0), new Vector3(0.45f, 0.95f, 0), 0.2f, 0.7f, 2.8f, new Color("c070ff"));
    protected override float Speed => 4.8f;
    protected override float KeepDistance => 6;
    private readonly List<MaskDecoy> _decoys = new();
    private Vector3 _lunge;

    protected override BossAttack? Choose(float distance, float roll)
    {
        _decoys.RemoveAll(d => !IsInstanceValid(d) || d.Dead);
        if (_decoys.Count == 0 && roll < (Enraged ? 0.45f : 0.3f)) return Bosses.Swap;
        if (distance < 8 && roll < 0.55f) return Bosses.Lunge;
        return Bosses.Masks;
    }

    protected override void Prepare()
    {
        if (Attack == Bosses.Lunge) Telegraph.ShowLane(2.4f, 10);
        else if (Attack == Bosses.Masks) Telegraph.ShowSector(4, 60);
    }

    protected override void Release()
    {
        if (Attack == Bosses.Masks) Throw(this, Enraged ? 5 : 3);
        else if (Attack == Bosses.Lunge) _lunge = Forward;
        else if (Attack == Bosses.Swap)
        {
            // Três lugares em volta do jogador: dois para as cópias, um para a verdadeira.
            float start = Random.Randf() * Mathf.Tau;
            int count = Enraged ? 3 : 2;
            for (int i = 0; i <= count; i++)
            {
                var spot = InArena(Player.GlobalPosition + Vector3.Forward.Rotated(Vector3.Up, start + i * Mathf.Tau / (count + 1)) * 8);
                if (i == count) { Teleport(spot); continue; }
                var decoy = new MaskDecoy { Owner_ = this, Player = Player, Position = spot + Vector3.Up * 0.4f };
                _decoys.Add(decoy);
                Add(decoy);
            }
            Sfx.Play(Arena, "parry", GlobalPosition, 2); // risada metálica
        }
    }

    protected override void Act(float dt, ref Vector3 move)
    {
        if (Attack != Bosses.Lunge) return;
        move = _lunge * 17;
        Strike();
    }

    /// <summary>Leque de máscaras na direção do jogador (usado também pelas cópias).</summary>
    public void Throw(Node3D from, int count)
    {
        var origin = from.GlobalPosition + Vector3.Up * 1.8f;
        var aim = (Player.GlobalPosition + Vector3.Up * 1.1f - origin).Normalized();
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) / 2f) * 0.32f;
            Add(new Projectile
            {
                Player = Player,
                Position = origin,
                Velocity = aim.Rotated(Vector3.Up, angle) * 14,
                Radius = 0.3f,
                Damage = Bosses.Masks.Damage,
                Color = new Color("e0c0ff"),
                Shape = AssetLibrary.GetMesh("mascaras_mask"),
                Spin = 10,
            });
        }
        Sfx.Play(Arena, "swing", origin, 0);
    }

    protected override void Cleanup()
    {
        foreach (var decoy in _decoys) if (IsInstanceValid(decoy)) decoy.QueueFree();
        _decoys.Clear();
    }

    protected override void Pose(ref BossPose pose, float progress)
    {
        // Gingado de bufão: balança mesmo parado.
        pose.Twist += Mathf.Sin(Time.GetTicksMsec() * 0.004f) * 0.15f;
        if (State == Phase.Active && Attack == Bosses.Lunge) { pose.Lean = 0.7f; pose.ArmRight = 1.6f; pose.ArmLeft = -0.6f; }
        if (State == Phase.Windup && Attack == Bosses.Masks) { pose.ArmRight = 2.6f * progress; pose.Twist = -0.5f * progress; }
    }
}

/// <summary>Cópia falsa das Máscaras: atira de vez em quando e some com um golpe.</summary>
public partial class MaskDecoy : Node3D, IHittable
{
    public Mascaras Owner_ { get; init; } = null!;
    public Player Player { get; init; } = null!;
    public bool Dead { get; private set; }
    public float BodyRadius => 0.7f;
    public bool Exposed => false;
    private float _time, _shot = 1.6f, _life = 14;
    private Node3D _model = null!;

    public override void _Ready()
    {
        AddToGroup(Enemy.Group);
        _model = new Node3D();
        AddChild(_model);
        var body = new Node3D { Position = new Vector3(0, 1.2f, 0) };
        _model.AddChild(body);
        body.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh("mascaras_body") });
        var head = new Node3D { Position = new Vector3(0, 1.05f, 0) };
        body.AddChild(head);
        head.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh("mascaras_head") });
        foreach (var side in new[] { -1, 1 })
        {
            var arm = new Node3D { Position = new Vector3(side * 0.45f, 0.95f, 0), Rotation = new Vector3(0.3f, 0, side * 0.2f) };
            body.AddChild(arm);
            arm.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh("mascaras_arm"), Scale = new Vector3(side, 1, 1) });
            var leg = new Node3D { Position = new Vector3(side * 0.2f, 1.2f, 0) };
            _model.AddChild(leg);
            leg.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh("mascaras_leg") });
        }
    }

    public void TakeHit(float damage, Vector3 knockback, bool heavy)
    {
        if (Dead) return;
        Dead = true;
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up * 1.6f, new Color("c070ff"), 50, 7);
        Sfx.Play(GetParent(), "parry", GlobalPosition, 0);
        QueueFree();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        if ((_life -= dt) <= 0 || !IsInstanceValid(Owner_) || Owner_.Dead) { TakeHit(0, Vector3.Zero, false); return; }
        var to = (Player.GlobalPosition - GlobalPosition) with { Y = 0 };
        if (to.LengthSquared() > 0.01f) Rotation = new Vector3(0, Mathf.Atan2(-to.X, -to.Z), 0);
        _model.Rotation = new Vector3(0, Mathf.Sin(_time * 4) * 0.15f, 0);
        if ((_shot -= dt) <= 0)
        {
            _shot = 2.4f;
            Owner_.Throw(this, 1);
        }
    }
}
