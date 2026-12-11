using System;
using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>Números e corpo de um tipo de inimigo comum.</summary>
public sealed record EnemyKind(
    string Prefix, float Health, float Damage, float ChaseSpeed, float LungeSpeed, float AttackDistance, float Reach,
    float Windup, float Lunge, float Recover, float Radius, float Height, float Hips, Vector3 Head, Vector3 Shoulder,
    float LegSpread, float Hunch, float Hand, string? Weapon, Color Blood, string HitSound, string AlertSound, string DieSound)
{
    /// <summary>Corcunda e rápido, ataca sozinho ou em dupla.</summary>
    public static readonly EnemyKind Rastejante = new("rastejante", 56, 14, 4.6f, 9, 2.4f, 1.7f, 0.55f, 0.2f, 0.75f,
        0.42f, 1.5f, 0.68f, new(0, 0.55f, -0.08f), new(0.31f, 0.42f, 0), 0.15f, -0.35f, -0.85f, null, new Color("b6f04a"), "hit", "alert", "die");

    /// <summary>Frágil e lento, mas vem em horda e golpeia de cima com a espada.</summary>
    public static readonly EnemyKind Skeleton = new("skeleton", 38, 15, 3.7f, 6, 2.6f, 2.1f, 0.7f, 0.24f, 0.9f,
        0.34f, 1.75f, 0.9f, new(0, 0.6f, 0), new(0.22f, 0.55f, 0), 0.1f, -0.08f, -0.6f, "skeleton_sword", new Color("e8e0c4"), "bone", "rattle", "bone_die");
}

/// <summary>
/// Inimigo comum (Rastejante ou Esqueleto). Sempre avisa antes de atacar (olhos acesos e corpo para trás),
/// para o jogador poder bloquear, aparar ou esquivar.
/// </summary>
public partial class Enemy : CharacterBody3D, IHittable
{
    public float BodyRadius => 0f;
    public EnemyKind Kind { get; init; } = EnemyKind.Rastejante;
    public bool Exposed => _exposed && _state == State.Stagger;
    private bool _exposed;
    public const string Group = "enemies";
    private enum State { Idle, Chase, Windup, Lunge, Recover, Stagger, Dead }

    private float Damage => Kind.Damage;
    private float ChaseSpeed => Kind.ChaseSpeed;
    private float LungeSpeed => Kind.LungeSpeed;
    private float AttackDistance => Kind.AttackDistance;
    private float Reach => Kind.Reach;
    private float WindupTime => Kind.Windup;
    private float LungeTime => Kind.Lunge;
    private float RecoverTime => Kind.Recover;

    public EnemyDirector Director { get; set; } = null!;
    public int SpawnId { get; set; }
    public bool Dead => _state == State.Dead;
    public bool Attacking => _state is State.Windup or State.Lunge;
    public float Health { get; private set; } = -1;

    private State _state = State.Idle;
    private float _time, _staggerTime, _walk, _flash, _cooldown;
    private bool _struck;
    private Vector3 _knock;
    private Node3D _model = null!, _body = null!, _head = null!, _leftArm = null!, _rightArm = null!, _leftLeg = null!, _rightLeg = null!;
    private OmniLight3D _warning = null!;
    private static readonly StandardMaterial3D FlashMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(1, 0.95f, 0.8f, 0.75f),
    };

    public override void _Ready()
    {
        AddToGroup(Group);
        Health = Kind.Health;
        CollisionLayer = Player.EnemyLayer;
        CollisionMask = Player.WorldLayer | Player.PlayerLayer | Player.EnemyLayer;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = Kind.Radius, Height = Kind.Height }, Position = new Vector3(0, Kind.Height / 2, 0) });

        _model = new Node3D();
        AddChild(_model);
        Node3D Part(Node3D parent, string mesh, Vector3 at, bool mirror = false)
        {
            var pivot = new Node3D { Position = at };
            parent.AddChild(pivot);
            var instance = new MeshInstance3D { Mesh = AssetLibrary.GetMesh(mesh) };
            if (mirror) instance.RotationDegrees = new Vector3(0, 0, 4);
            pivot.AddChild(instance);
            return pivot;
        }
        var k = Kind;
        _body = Part(_model, k.Prefix + "_body", new Vector3(0, k.Hips, 0));
        _head = Part(_body, k.Prefix + "_head", k.Head);
        _leftArm = Part(_body, k.Prefix + "_arm", k.Shoulder with { X = -k.Shoulder.X });
        _rightArm = Part(_body, k.Prefix + "_arm", k.Shoulder, true);
        _leftLeg = Part(_model, k.Prefix + "_leg", new Vector3(-k.LegSpread, k.Hips - 0.02f, 0));
        _rightLeg = Part(_model, k.Prefix + "_leg", new Vector3(k.LegSpread, k.Hips - 0.02f, 0));
        if (k.Weapon != null)
            _rightArm.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh(k.Weapon), Position = new Vector3(0, k.Hand, -0.01f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) });
        _warning = new OmniLight3D { Position = new Vector3(0, 1.4f, -0.5f), LightColor = new Color("ff3a20"), OmniRange = 4, LightEnergy = 0 };
        AddChild(_warning);
    }

    public void TakeHit(float damage, Vector3 knockback, bool heavy)
    {
        if (Dead) return;
        Health -= damage;
        _exposed = false;
        _flash = 0.1f;
        SetFlash(true);
        _knock = knockback;
        var at = GlobalPosition + new Vector3(0, 1.1f, 0);
        Effects.Burst(GetParent(), at, Kind.Blood, heavy ? 30 : 16, heavy ? 7 : 5);
        Sfx.Play(GetParent(), Kind.HitSound, at, 0);
        if (Health <= 0) Die();
        // Golpe leve interrompe o começo do ataque, mas não o instante final do aviso.
        else if (heavy || _state != State.Windup || _time < WindupTime * 0.65f) Stagger(heavy ? 0.65f : 0.3f);
    }

    public void Stagger(float duration)
    {
        if (Dead) return;
        _staggerTime = duration;
        Enter(State.Stagger);
    }

    private void Die()
    {
        Enter(State.Dead);
        CollisionLayer = 0;
        CollisionMask = Player.WorldLayer;
        Sfx.Play(GetParent(), Kind.DieSound, GlobalPosition + Vector3.Up, -2);
        if (Kind == EnemyKind.Skeleton) Effects.Burst(GetParent(), GlobalPosition + Vector3.Up * 0.9f, Kind.Blood, 40, 6); // os ossos se espalham
        Director.ReportDeath(this);
    }

    private void Enter(State state)
    {
        _state = state;
        _time = 0;
        _warning.LightEnergy = 0;
    }

    private void SetFlash(bool on)
    {
        foreach (var node in _model.FindChildren("*", nameof(MeshInstance3D), true, false))
            ((MeshInstance3D)node).MaterialOverlay = on ? FlashMaterial : null;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        _cooldown -= dt;
        if (_flash > 0 && (_flash -= dt) <= 0) SetFlash(false);

        var player = Director.Player;
        var toPlayer = (player.GlobalPosition - GlobalPosition) with { Y = 0 };
        float distance = toPlayer.Length();
        var move = Vector3.Zero;
        var face = Vector3.Zero;

        switch (_state)
        {
            case State.Idle:
                if (!player.Dead && !Director.PlayerIsSheltered(this) && distance < 16 && (distance < 6 || Director.CanSee(this)))
                {
                    Sfx.Play(GetParent(), Kind.AlertSound, GlobalPosition + Vector3.Up, -4);
                    Enter(State.Chase);
                }
                break;
            case State.Chase:
                if (player.Dead || distance > 60 || Director.PlayerIsSheltered(this)) { Enter(State.Idle); break; }
                var next = distance < 7 && Director.CanSee(this) ? player.GlobalPosition : Director.NextStep(this);
                var heading = (next - GlobalPosition) with { Y = 0 };
                face = heading;
                if (distance > AttackDistance * 0.8f && heading.LengthSquared() > 0.04f) move = heading.Normalized() * ChaseSpeed;
                if (distance <= AttackDistance && _cooldown <= 0 && Director.MayAttack() && Director.CanSee(this))
                {
                    Sfx.Play(GetParent(), "growl", GlobalPosition + Vector3.Up, -2);
                    Enter(State.Windup);
                }
                break;
            case State.Windup:
                face = toPlayer;
                _warning.LightEnergy = 3 * _time / WindupTime;
                if (_time >= WindupTime) { _struck = false; Enter(State.Lunge); }
                break;
            case State.Lunge:
                move = -GlobalBasis.Z * LungeSpeed;
                if (!_struck && distance <= Reach && toPlayer.Normalized().Dot(-GlobalBasis.Z) > 0.5f)
                {
                    _struck = true;
                    var outcome = player.ReceiveHit(Damage, GlobalPosition);
                    if (outcome == HitOutcome.Parried) { Stagger(1.5f); _exposed = true; _knock = -toPlayer.Normalized() * 6; break; }
                }
                if (_struck) move = Vector3.Zero;
                if (_time >= LungeTime) { _cooldown = 0.5f + GD.Randf(); Enter(State.Recover); }
                break;
            case State.Recover:
                if (_time >= RecoverTime) Enter(State.Chase);
                break;
            case State.Stagger:
                if (_time >= _staggerTime) Enter(State.Chase);
                break;
        }

        if (face.LengthSquared() > 0.01f)
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-face.X, -face.Z), 1 - Mathf.Exp(-10 * dt)), 0);

        _knock = _knock.MoveToward(Vector3.Zero, 26 * dt);
        Velocity = new Vector3(move.X + _knock.X, IsOnFloor() ? 0 : Velocity.Y - 20 * dt, move.Z + _knock.Z);
        MoveAndSlide();
        Animate(dt, new Vector2(move.X, move.Z).Length());
    }

    private void Animate(float dt, float speed)
    {
        _walk += dt * speed * 2.4f;
        float step = Mathf.Sin(_walk) * Mathf.Min(speed / ChaseSpeed, 1);
        float breathe = Mathf.Sin(Time.GetTicksMsec() * 0.003f + SpawnId) * 0.04f;
        if (Kind == EnemyKind.Skeleton) breathe += Mathf.Sin(Time.GetTicksMsec() * 0.02f + SpawnId) * 0.015f; // ossos chacoalhando
        float lean = Kind.Hunch, armLeft = 0.2f + step * 0.6f, armRight = 0.2f - step * 0.6f, head = 0.3f + breathe, side = 0, sharpness = 14;

        switch (_state)
        {
            case State.Windup:
                lean = 0.35f; armLeft = armRight = 2.7f; head = -0.35f;
                side = Mathf.Sin(_time * 55) * 0.07f;
                break;
            case State.Lunge:
                lean = -0.9f; armLeft = armRight = 1.1f; head = 0.7f; sharpness = 35;
                break;
            case State.Recover:
                lean = -0.7f; armLeft = armRight = 0.5f; head = 0.1f; sharpness = 7;
                break;
            case State.Stagger:
                lean = 0.6f; armLeft = -0.7f; armRight = 1.4f; head = -0.6f; side = 0.25f; sharpness = 22;
                break;
        }

        float blend = 1 - Mathf.Exp(-sharpness * dt);
        static void Tilt(Node3D part, float x, float z, float blend) =>
            part.Rotation = part.Rotation.Lerp(new Vector3(x, 0, z), blend);

        if (_state == State.Dead)
        {
            // Cai de costas, desmonta e afunda.
            Tilt(_body, 0.9f, 0.5f, blend * 0.6f);
            _model.Rotation = _model.Rotation.Lerp(new Vector3(1.45f, 0, 0), 1 - Mathf.Exp(-6 * dt));
            if (_time > 2.5f) _model.Position -= new Vector3(0, dt * 0.35f, 0);
            if (_time > 4.5f) QueueFree();
            return;
        }
        Tilt(_body, lean + breathe, side, blend);
        Tilt(_head, head, -side, blend);
        Tilt(_leftArm, armLeft, -0.12f, blend);
        Tilt(_rightArm, armRight, 0.12f, blend);
        Tilt(_leftLeg, step * 0.8f, 0, blend);
        Tilt(_rightLeg, -step * 0.8f, 0, blend);
    }
}
