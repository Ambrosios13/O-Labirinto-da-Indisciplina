using System;
using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>
/// O Carcereiro (a Raiva). Só o empurrão pode ser bloqueado ou aparado; varredura, esmagamento e
/// investida exigem esquiva ou distância. Abaixo da metade da vida, a gaiola quebra.
/// </summary>
public partial class Warden : CharacterBody3D, IHittable, IBoss
{
    public int BossId => 0;
    public float MaxHealth => Bosses.FirstHealth;
    private enum State { Dormant, Intro, Approach, Windup, Active, Recover, Stunned, Breaking, Dead }

    private const float WalkSpeed = 3.4f, EnragedSpeed = 5.2f, ChargeSpeed = 17;
    private const int HeavyHitsToStun = 4;

    public Player Player { get; set; } = null!;
    /// <summary>Centro da arena; o boss não sai dela.</summary>
    public Vector3 Home { get; set; }
    public event Action? Slain;

    public float Health { get; private set; } = Bosses.FirstHealth;
    public bool Enraged { get; private set; }
    public bool Dead => _state == State.Dead;
    public bool Awake => _state is not (State.Dormant or State.Dead);
    public float BodyRadius => 1.1f;
    public bool Exposed => _exposed && _state == State.Stunned;
    private bool _exposed;

    private State _state = State.Dormant;
    private BossAttack _attack = Bosses.Bash;
    private BossAttack? _last;
    private float _time, _walk, _flash, _stun, _side = 1;
    private int _heavyHits, _repeats;
    private bool _struck, _followUp;
    private Vector3 _chargeDirection;
    private Node3D _model = null!, _body = null!, _head = null!, _leftArm = null!, _rightArm = null!, _leftLeg = null!, _rightLeg = null!;
    private MeshInstance3D _headMesh = null!, _ball = null!;
    private readonly MeshInstance3D[] _chain = new MeshInstance3D[9];
    private Telegraph _telegraph = null!;
    private static readonly StandardMaterial3D FlashMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(1, 0.9f, 0.8f, 0.55f),
    };

    public override void _Ready()
    {
        AddToGroup(Enemy.Group);
        CollisionLayer = Player.EnemyLayer;
        CollisionMask = Player.WorldLayer | Player.PlayerLayer;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = BodyRadius, Height = 3.2f }, Position = new Vector3(0, 1.6f, 0) });
        FloorSnapLength = 0.5f;

        _model = new Node3D();
        AddChild(_model);
        Node3D Part(Node3D parent, string mesh, Vector3 at)
        {
            var pivot = new Node3D { Position = at };
            parent.AddChild(pivot);
            pivot.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh(mesh) });
            return pivot;
        }
        _body = Part(_model, "warden_body", new Vector3(0, 1.35f, 0));
        _head = Part(_body, "warden_head", new Vector3(0, 1.45f, -0.2f));
        _headMesh = _head.GetChild<MeshInstance3D>(0);
        _leftArm = Part(_body, "warden_arm", new Vector3(-0.95f, 1.1f, 0));
        _rightArm = Part(_body, "warden_arm", new Vector3(0.95f, 1.1f, 0));
        _leftLeg = Part(_model, "warden_leg", new Vector3(-0.45f, 1.35f, 0));
        _rightLeg = Part(_model, "warden_leg", new Vector3(0.45f, 1.35f, 0));

        _ball = new MeshInstance3D { Mesh = AssetLibrary.GetMesh("warden_ball"), TopLevel = true };
        AddChild(_ball);
        var link = new TorusMesh
        {
            InnerRadius = 0.08f,
            OuterRadius = 0.17f,
            Rings = 14,
            RingSegments = 7,
            Material = new StandardMaterial3D { AlbedoColor = new Color("6a6f7a"), Metallic = 0.7f, Roughness = 0.45f },
        };
        for (int i = 0; i < _chain.Length; i++) AddChild(_chain[i] = new MeshInstance3D { Mesh = link, TopLevel = true });

        _telegraph = new Telegraph { TopLevel = true, Visible = false };
        AddChild(_telegraph);
        _ball.GlobalPosition = GlobalPosition + new Vector3(1.6f, 0.45f, 0);
    }

    /// <summary>Volta a dormir com a vida cheia (jogador morreu ou fugiu).</summary>
    public void Reset()
    {
        if (Dead) return;
        Health = Bosses.FirstHealth;
        Enraged = false;
        _headMesh.Mesh = AssetLibrary.GetMesh("warden_head");
        _heavyHits = 0;
        GlobalPosition = Home;
        Velocity = Vector3.Zero;
        Enter(State.Dormant);
    }

    public void TakeHit(float damage, Vector3 knockback, bool heavy)
    {
        _exposed = false;
        if (Dead || _state == State.Breaking) return;
        if (_state == State.Dormant) Enter(State.Intro);
        Health -= _state == State.Stunned ? damage * 1.3f : damage;
        _flash = 0.09f;
        SetFlash(true);
        var at = GlobalPosition + new Vector3(0, 2, 0) + (Player.GlobalPosition - GlobalPosition).Normalized() * BodyRadius;
        Effects.Burst(GetParent(), at, new Color("ff6a4a"), heavy ? 34 : 18, heavy ? 8 : 5);
        Sfx.Play(GetParent(), "hit", at, 2);

        if (Health <= 0) Die();
        else if (!Enraged && Health <= Bosses.FirstHealth / 2)
        {
            Enraged = true;
            Sfx.Play(GetParent(), "roar", GlobalPosition + Vector3.Up * 2, 8);
            Enter(State.Breaking);
        }
        else if (heavy && _state != State.Stunned && ++_heavyHits >= HeavyHitsToStun) Stun(1.8f);
    }

    private void Stun(float duration)
    {
        _exposed = false;
        _heavyHits = 0;
        _stun = duration;
        Enter(State.Stunned);
    }

    private void Die()
    {
        Enter(State.Dead);
        CollisionLayer = 0;
        CollisionMask = Player.WorldLayer;
        Sfx.Play(GetParent(), "roar", GlobalPosition + Vector3.Up * 2, 6);
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up * 2, new Color("ffd060"), 80, 11);
        Slain?.Invoke();
    }

    private void Enter(State state)
    {
        _state = state;
        _time = 0;
        _telegraph.Visible = false;
    }

    private void SetFlash(bool on)
    {
        foreach (var node in _model.FindChildren("*", nameof(MeshInstance3D), true, false))
            ((MeshInstance3D)node).MaterialOverlay = on ? FlashMaterial : null;
    }

    private float Windup => Mathf.Max(Bosses.MinWindup, _attack.Windup * (Enraged ? Bosses.EnragedWindup : 1));

    private void Begin(BossAttack attack)
    {
        _repeats = attack == _last ? _repeats + 1 : 0;
        _last = _attack = attack;
        _struck = false;
        _side = -_side;
        Enter(State.Windup);
        Sfx.Play(GetParent(), "growl", GlobalPosition + Vector3.Up * 2, 6);
        if (attack == Bosses.Slam) _telegraph.ShowSector(attack.Reach, 360);
        else if (attack == Bosses.Charge) _telegraph.ShowLane(attack.Reach * 1.6f, 22);
        else _telegraph.ShowSector(attack.Reach, attack.ArcDegrees);
        PlaceTelegraph();
    }

    private BossAttack? Choose(float distance)
    {
        float roll = GD.Randf();
        BossAttack? choice =
            distance < 3.8f ? (roll < 0.45f ? Bosses.Bash : roll < 0.75f ? Bosses.Slam : Bosses.Sweep)
            : distance < 6 ? (roll < 0.6f ? Bosses.Sweep : Bosses.Slam)
            : Enraged && distance > 8 && roll < 0.8f ? Bosses.Charge
            : null;
        // Nunca o mesmo golpe três vezes seguidas.
        if (choice != null && choice == _last && _repeats >= 1) choice = choice == Bosses.Sweep ? Bosses.Slam : Bosses.Sweep;
        return choice;
    }

    private Vector3 Forward => -GlobalBasis.Z;
    private Vector3 SlamPoint => GlobalPosition + Forward * 2.8f;

    private void TryStrike()
    {
        if (_struck) return;
        var offset = (Player.GlobalPosition - GlobalPosition) with { Y = 0 };
        bool inside;
        if (_attack == Bosses.Slam)
            inside = ((Player.GlobalPosition - SlamPoint) with { Y = 0 }).Length() <= _attack.Reach;
        else
            inside = offset.Length() <= _attack.Reach &&
                     (_attack.ArcDegrees >= 360 || offset.Normalized().Dot(Forward) >= Mathf.Cos(Mathf.DegToRad(_attack.ArcDegrees / 2)));
        if (!inside) return;
        _struck = true;
        if (Player.ReceiveHit(_attack.Damage, GlobalPosition, _attack.Unblockable) == HitOutcome.Parried) { Stun(1.6f); _exposed = true; }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        if (_flash > 0 && (_flash -= dt) <= 0) SetFlash(false);

        var toPlayer = (Player.GlobalPosition - GlobalPosition) with { Y = 0 };
        float distance = toPlayer.Length();
        var fromHome = Player.GlobalPosition - Home;
        bool inArena = Mathf.Abs(fromHome.X) < 32.5f && Mathf.Abs(fromHome.Z) < 32.5f;
        bool gone = Player.Dead || Mathf.Abs(fromHome.X) > 38 || Mathf.Abs(fromHome.Z) > 38;
        if (Awake && gone) Reset();

        var move = Vector3.Zero;
        Vector3? face = null;
        float turn = 8;

        switch (_state)
        {
            case State.Dormant:
                if (inArena && !Player.Dead)
                {
                    Sfx.Play(GetParent(), "roar", GlobalPosition + Vector3.Up * 2, 6);
                    Enter(State.Intro);
                }
                break;
            case State.Intro:
                face = toPlayer;
                if (_time >= 1.4f) Enter(State.Approach);
                break;
            case State.Breaking:
                if (_time > 1.1f && _headMesh.Mesh != AssetLibrary.GetMesh("warden_head_free"))
                {
                    _headMesh.Mesh = AssetLibrary.GetMesh("warden_head_free");
                    Effects.Burst(GetParent(), _head.GlobalPosition, new Color("9aa0ad"), 60, 9);
                    Sfx.Play(GetParent(), "block", _head.GlobalPosition, 8);
                    Player.Shake(0.5f);
                }
                if (_time >= 2) Enter(State.Approach);
                break;
            case State.Approach:
                face = toPlayer;
                if (distance > 2.8f) move = toPlayer.Normalized() * (Enraged ? EnragedSpeed : WalkSpeed);
                // Preso num pilar: contorna de lado.
                if (_time > 0.3f && move != Vector3.Zero && GetRealVelocity().Length() < 1) move = move.Rotated(Vector3.Up, _side * 1.3f);
                if (_time >= (Enraged ? 0.25f : 0.5f) && Choose(distance) is { } next) Begin(next);
                break;
            case State.Windup:
                // Mira até perto do fim; depois trava, para a esquiva funcionar.
                if (_time < Windup * 0.68f) face = toPlayer;
                turn = 5;
                _telegraph.SetProgress(_time / Windup);
                if (_time >= Windup)
                {
                    _chargeDirection = Forward;
                    Enter(State.Active);
                    Sfx.Play(GetParent(), "swing_heavy", GlobalPosition + Vector3.Up * 2, 8);
                }
                break;
            case State.Active:
                if (_attack == Bosses.Bash) move = Forward * 7;
                if (_attack == Bosses.Charge) move = _chargeDirection * ChargeSpeed;
                TryStrike();
                if (_state != State.Active) break; // aparado
                if (_attack == Bosses.Charge && _time > 0.12f && IsOnWall())
                {
                    // Bateu num pilar ou na parede: a abertura para o jogador.
                    Sfx.Play(GetParent(), "slam", GlobalPosition + Vector3.Up, 8);
                    Effects.Burst(GetParent(), GlobalPosition + Forward + Vector3.Up * 2, new Color("b0a890"), 50, 8);
                    Player.Shake(0.4f);
                    Stun(2.4f);
                    break;
                }
                if (_time >= _attack.Active)
                {
                    if (_attack == Bosses.Slam)
                    {
                        Sfx.Play(GetParent(), "slam", SlamPoint, 10);
                        Effects.Burst(GetParent(), SlamPoint + Vector3.Up * 0.2f, new Color("c8a878"), 70, 9);
                        Player.Shake(distance < 14 ? 0.55f : 0.2f);
                    }
                    // Enfurecido, emenda uma segunda varredura.
                    _followUp = Enraged && _attack == Bosses.Sweep && !_followUp && GD.Randf() < 0.6f;
                    if (_followUp) Begin(Bosses.Sweep);
                    else Enter(State.Recover);
                }
                break;
            case State.Recover:
                if (_time >= _attack.Recover * (Enraged ? 0.8f : 1)) Enter(State.Approach);
                break;
            case State.Stunned:
                if (_time >= _stun) Enter(State.Approach);
                break;
        }

        if (face is { } direction && direction.LengthSquared() > 0.01f)
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-direction.X, -direction.Z), 1 - Mathf.Exp(-turn * dt)), 0);

        Velocity = new Vector3(move.X, IsOnFloor() ? 0 : Velocity.Y - 20 * dt, move.Z);
        MoveAndSlide();
        if (_telegraph.Visible) PlaceTelegraph();
        Animate(dt, new Vector2(move.X, move.Z).Length());
    }

    private void PlaceTelegraph()
    {
        var at = _attack == Bosses.Slam ? SlamPoint : GlobalPosition;
        _telegraph.GlobalPosition = new Vector3(at.X, Home.Y - 0.2f, at.Z);
        _telegraph.GlobalRotation = new Vector3(0, Rotation.Y, 0);
    }

    private void Animate(float dt, float speed)
    {
        _walk += dt * speed * 1.3f;
        float step = Mathf.Sin(_walk) * Mathf.Min(speed / WalkSpeed, 1);
        float lean = -0.2f, armLeft = 0.25f + step * 0.4f, armRight = 0.25f - step * 0.4f, head = 0.2f, twist = 0, sharpness = 10;
        float progress = _state == State.Windup ? _time / Windup : 0;

        // A bola: onde ela está indica qual golpe vem.
        var ball = new Vector3(1.7f, 0.45f, -0.4f);
        switch (_state)
        {
            case State.Windup when _attack == Bosses.Sweep:
                twist = -_side * 1.0f; armRight = armLeft = 1.4f; ball = new Vector3(_side * 3.2f, 1.2f, 1.6f);
                break;
            case State.Active when _attack == Bosses.Sweep:
                float angle = _side * Mathf.Lerp(1.9f, -1.9f, _time / _attack.Active);
                twist = -angle * 0.5f; armRight = armLeft = 1.5f; sharpness = 40;
                ball = new Vector3(Mathf.Sin(angle) * 5.4f, 1.1f, -Mathf.Cos(angle) * 5.4f);
                break;
            case State.Windup when _attack == Bosses.Slam:
                lean = 0.45f; armRight = armLeft = 2.9f; ball = new Vector3(0, 5.2f, 0.8f);
                break;
            case State.Active when _attack == Bosses.Slam:
            case State.Recover when _attack == Bosses.Slam:
                lean = -0.9f; armRight = armLeft = 0.9f; head = 0.5f; sharpness = 35; ball = new Vector3(0, 0.45f, -2.8f);
                break;
            case State.Windup when _attack == Bosses.Bash:
                lean = 0.3f; armLeft = -0.8f; armRight = -0.8f;
                break;
            case State.Active when _attack == Bosses.Bash:
                lean = -0.7f; armLeft = armRight = 1.5f; sharpness = 35;
                break;
            case State.Windup when _attack == Bosses.Charge:
                lean = -0.75f; head = 0.55f; armLeft = armRight = -0.9f; ball = new Vector3(1.2f, 0.45f, 1.8f);
                break;
            case State.Active when _attack == Bosses.Charge:
                lean = -0.85f; head = 0.55f; armLeft = armRight = -1.1f; ball = new Vector3(0.9f, 1.0f, 2.8f);
                break;
            case State.Intro or State.Breaking:
                lean = 0.35f; armLeft = armRight = 2.2f; head = -0.5f;
                twist = Mathf.Sin(_time * 30) * 0.05f;
                break;
            case State.Stunned:
                lean = -0.75f; head = 0.7f; armLeft = armRight = 0.2f; twist = Mathf.Sin(_time * 4) * 0.2f;
                break;
        }
        if (progress > 0.75f) twist += Mathf.Sin(_time * 60) * 0.03f; // tremor antes de soltar

        float blend = 1 - Mathf.Exp(-sharpness * dt);
        static void Turn(Node3D part, Vector3 target, float blend) => part.Rotation = part.Rotation.Lerp(target, blend);

        if (_state == State.Dead)
        {
            _model.Rotation = _model.Rotation.Lerp(new Vector3(-1.5f, 0, 0.15f), 1 - Mathf.Exp(-2.5f * dt));
            if (_time > 2.5f) _model.Position -= new Vector3(0, dt * 0.45f, 0);
            ball = new Vector3(1.9f, 0.45f, -0.4f);
        }
        else
        {
            Turn(_body, new Vector3(lean + Mathf.Sin(Time.GetTicksMsec() * 0.002f) * 0.03f, twist, 0), blend);
            Turn(_head, new Vector3(head, 0, 0), blend);
            Turn(_leftArm, new Vector3(armLeft, 0, -0.15f), blend);
            Turn(_rightArm, new Vector3(armRight, 0, 0.15f), blend);
            Turn(_leftLeg, new Vector3(step * 0.6f, 0, 0), blend);
            Turn(_rightLeg, new Vector3(-step * 0.6f, 0, 0), blend);
        }

        var target = GlobalTransform * ball;
        float follow = _state == State.Active && _attack == Bosses.Sweep ? 45 : 12;
        _ball.GlobalPosition = _ball.GlobalPosition.Lerp(target, 1 - Mathf.Exp(-follow * dt));
        var hand = _rightArm.GlobalTransform * new Vector3(0, -1.65f, -0.1f);
        for (int i = 0; i < _chain.Length; i++)
        {
            float t = (i + 0.5f) / _chain.Length;
            var point = hand.Lerp(_ball.GlobalPosition, t);
            point.Y -= Mathf.Sin(t * Mathf.Pi) * 0.35f;
            _chain[i].GlobalPosition = point;
            _chain[i].Rotation = new Vector3(i % 2 == 0 ? Mathf.Pi / 2 : 0, i * 0.7f, 0);
        }
        bool visible = !(_state == State.Dead && _time > 4);
        _ball.Visible = visible;
        foreach (var piece in _chain) piece.Visible = visible;
        _model.Visible = visible;
    }
}
