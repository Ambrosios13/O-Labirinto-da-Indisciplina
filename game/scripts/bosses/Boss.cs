using System;
using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>O que o mundo, o HUD e o goblin precisam saber de qualquer boss.</summary>
public interface IBoss
{
    int BossId { get; }
    float Health { get; }
    float MaxHealth { get; }
    bool Awake { get; }
    bool Dead { get; }
    bool Enraged { get; }
    Vector3 Home { get; }
    Vector3 GlobalPosition { get; }
    event Action? Slain;
    void Reset();
}

/// <summary>Proporções do corpo (iguais às do gerador em asset-studio/generators/bosses.js).</summary>
public sealed record BossBody(string Prefix, float Hips, Vector3 Head, Vector3 Shoulder, float LegSpread, float Radius, float Height, Color Blood);

/// <summary>Pose pedida a cada quadro: inclinação, giro, braços (X levanta para a frente), cabeça, passada.</summary>
public struct BossPose
{
    public float Lean, Twist, ArmLeft, ArmRight, Spread, Head, Step, Sharpness, Spin;
    public Vector3 Offset;
}

/// <summary>
/// Base dos bosses novos: acordar, aproximar, avisar, golpear, recuperar, atordoar, fase dois e morte.
/// Cada boss só decide QUAL golpe e o que o golpe faz.
/// </summary>
public abstract partial class Boss : CharacterBody3D, IHittable, IBoss
{
    protected enum Phase { Dormant, Intro, Approach, Windup, Active, Recover, Stunned, Dead }
    private const float ArenaHalf = 32.5f, LeaveHalf = 38;

    public int BossId { get; init; }
    public Player Player { get; init; } = null!;
    public WorldManager? World { get; init; }
    public Vector3 Home { get; init; }
    public event Action? Slain;

    public float Health { get; protected set; }
    public float MaxHealth => BossId >= GameState.FirstBosses ? Bosses.FinalHealth : Bosses.FirstHealth;
    public bool Enraged { get; private set; }
    public bool Dead => State == Phase.Dead;
    public bool Awake => State is not (Phase.Dormant or Phase.Dead);
    public virtual float BodyRadius => Body.Radius;
    public bool Exposed => _exposed && State == Phase.Stunned;

    protected abstract BossBody Body { get; }
    protected abstract float Speed { get; }
    /// <summary>Até onde ele chega perto antes de parar (o Adiador gosta de distância).</summary>
    protected virtual float KeepDistance => 2.8f;
    protected abstract BossAttack? Choose(float distance, float roll);
    /// <summary>Início do aviso: por padrão, um setor no chão do tamanho do golpe.</summary>
    protected virtual void Prepare() => Telegraph.ShowSector(Attack.Reach, Attack.ArcDegrees);
    /// <summary>Durante o golpe. Por padrão acerta quem está no setor.</summary>
    protected virtual void Act(float dt, ref Vector3 move) => Strike();
    /// <summary>Instante em que o golpe começa (projéteis, bombas).</summary>
    protected virtual void Release() { }
    protected virtual void Think(float dt, ref Vector3 move) { }
    /// <summary>Quanto do dano entra (o Espelho devolve, as Máscaras fogem).</summary>
    protected virtual float Absorb(float damage) => damage;
    protected virtual void Pose(ref BossPose pose, float progress) { }
    protected virtual void Build() { }
    protected virtual void Enrage() { }
    protected virtual void Cleanup() { }

    protected Phase State { get; private set; } = Phase.Dormant;
    protected float T;
    protected BossAttack Attack = Bosses.Bash;
    protected BossAttack? Last;
    protected Telegraph Telegraph = null!;
    protected Node3D Model = null!, Torso = null!, HeadPivot = null!, LeftArm = null!, RightArm = null!, LeftLeg = null!, RightLeg = null!;
    protected Vector3 ToPlayer;
    protected float Distance;
    protected bool Struck;
    protected readonly RandomNumberGenerator Random = new();
    protected Vector3 Forward => -GlobalBasis.Z;
    protected float Windup => Mathf.Max(Bosses.MinWindup, Attack.Windup * (Enraged ? Bosses.EnragedWindup : 1));
    protected Node Arena => GetParent();

    private float _flash, _stun, _walk, _side = 1;
    private Vector3 _offset;
    private int _repeats;
    private bool _exposed, _released;
    private static readonly StandardMaterial3D FlashMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(1, 0.9f, 0.8f, 0.55f),
    };

    public override void _Ready()
    {
        Random.Randomize();
        Health = MaxHealth;
        AddToGroup(Enemy.Group);
        CollisionLayer = Player.EnemyLayer;
        CollisionMask = Player.WorldLayer | Player.PlayerLayer;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = Body.Radius, Height = Body.Height }, Position = new Vector3(0, Body.Height / 2, 0) });
        FloorSnapLength = 0.5f;

        Model = new Node3D();
        AddChild(Model);
        Node3D Part(Node3D parent, string mesh, Vector3 at)
        {
            var pivot = new Node3D { Position = at };
            parent.AddChild(pivot);
            pivot.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh(mesh) });
            return pivot;
        }
        var b = Body;
        Torso = Part(Model, b.Prefix + "_body", new Vector3(0, b.Hips, 0));
        HeadPivot = Part(Torso, b.Prefix + "_head", b.Head);
        LeftArm = Part(Torso, b.Prefix + "_arm", b.Shoulder with { X = -b.Shoulder.X });
        RightArm = Part(Torso, b.Prefix + "_arm", b.Shoulder);
        RightArm.GetChild<Node3D>(0).Scale = new Vector3(-1, 1, 1); // braço espelhado
        LeftLeg = Part(Model, b.Prefix + "_leg", new Vector3(-b.LegSpread, b.Hips, 0));
        RightLeg = Part(Model, b.Prefix + "_leg", new Vector3(b.LegSpread, b.Hips, 0));
        Telegraph = new Telegraph { TopLevel = true, Visible = false };
        AddChild(Telegraph);
        Build();
    }

    public void Reset()
    {
        if (Dead) return;
        Health = MaxHealth;
        Enraged = false;
        GlobalPosition = Home;
        Velocity = Vector3.Zero;
        Model.Rotation = Vector3.Zero;
        Cleanup();
        Enter(Phase.Dormant);
    }

    public void TakeHit(float damage, Vector3 knockback, bool heavy)
    {
        _exposed = false;
        if (Dead) return;
        if (State == Phase.Dormant) Enter(Phase.Intro);
        damage = Absorb(damage);
        if (damage <= 0) return;
        Health -= State == Phase.Stunned ? damage * 1.3f : damage;
        _flash = 0.09f;
        SetFlash(true);
        var at = GlobalPosition + Vector3.Up * Body.Height * 0.6f + (Player.GlobalPosition - GlobalPosition).Normalized() * Body.Radius;
        Effects.Burst(Arena, at, Body.Blood, heavy ? 34 : 18, heavy ? 8 : 5);
        Sfx.Play(Arena, "hit", at, 2);
        if (Health <= 0) Die();
        else if (!Enraged && Health <= MaxHealth / 2)
        {
            Enraged = true;
            Sfx.Play(Arena, "roar", GlobalPosition + Vector3.Up * 2, 8);
            Effects.Burst(Arena, GlobalPosition + Vector3.Up * 2, Body.Blood, 60, 9);
            Enrage();
            Stun(1.2f);
        }
    }

    protected void Stun(float duration, bool exposed = false)
    {
        _stun = duration;
        Enter(Phase.Stunned);
        _exposed = exposed;
    }

    private void Die()
    {
        Enter(Phase.Dead);
        CollisionLayer = 0;
        CollisionMask = Player.WorldLayer;
        Cleanup();
        Sfx.Play(Arena, "roar", GlobalPosition + Vector3.Up * 2, 6);
        Effects.Burst(Arena, GlobalPosition + Vector3.Up * 2, new Color("ffd060"), 80, 11);
        Slain?.Invoke();
    }

    protected void Enter(Phase phase)
    {
        State = phase;
        T = 0;
        Telegraph.Visible = false;
    }

    private void SetFlash(bool on)
    {
        foreach (var node in Model.FindChildren("*", nameof(MeshInstance3D), true, false))
            ((MeshInstance3D)node).MaterialOverlay = on ? FlashMaterial : null;
    }

    protected void Begin(BossAttack attack)
    {
        _repeats = attack == Last ? _repeats + 1 : 0;
        Last = Attack = attack;
        Struck = false;
        _released = false;
        _side = -_side;
        Enter(Phase.Windup);
        Sfx.Play(Arena, "growl", GlobalPosition + Vector3.Up * 2, 6);
        Prepare();
        PlaceTelegraph();
    }

    /// <summary>Acerta quem estiver no setor do golpe atual (uma vez por golpe). Aparado, o boss cambaleia exposto.</summary>
    protected HitOutcome? Strike(Vector3? center = null)
    {
        if (Struck) return null;
        var origin = center ?? GlobalPosition;
        var offset = (Player.GlobalPosition - origin) with { Y = 0 };
        bool inside = offset.Length() <= Attack.Reach + 0.3f &&
                      (Attack.ArcDegrees >= 360 || offset.Normalized().Dot(Forward) >= Mathf.Cos(Mathf.DegToRad(Attack.ArcDegrees / 2)));
        if (!inside) return null;
        Struck = true;
        var outcome = Player.ReceiveHit(Attack.Damage, GlobalPosition, Attack.Unblockable);
        if (outcome == HitOutcome.Parried) Stun(1.6f, true);
        return outcome;
    }

    protected void Add(Node node) => Arena.AddChild(node);

    /// <summary>Um ponto dentro da arena (longe das paredes).</summary>
    protected Vector3 InArena(Vector3 point)
    {
        var offset = point - Home;
        return Home + new Vector3(Mathf.Clamp(offset.X, -26, 26), 0, Mathf.Clamp(offset.Z, -26, 26));
    }

    protected void Teleport(Vector3 to)
    {
        Effects.Burst(Arena, GlobalPosition + Vector3.Up * 1.5f, Body.Blood, 40, 6);
        GlobalPosition = InArena(to) + Vector3.Up * 0.4f;
        Effects.Burst(Arena, GlobalPosition + Vector3.Up * 1.5f, Body.Blood, 40, 6);
        Sfx.Play(Arena, "dodge", GlobalPosition, 6);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        T += dt;
        if (_flash > 0 && (_flash -= dt) <= 0) SetFlash(false);

        ToPlayer = (Player.GlobalPosition - GlobalPosition) with { Y = 0 };
        Distance = ToPlayer.Length();
        var fromHome = Player.GlobalPosition - Home;
        bool inArena = Mathf.Abs(fromHome.X) < ArenaHalf && Mathf.Abs(fromHome.Z) < ArenaHalf;
        bool gone = Player.Dead || Mathf.Abs(fromHome.X) > LeaveHalf || Mathf.Abs(fromHome.Z) > LeaveHalf;
        if (Awake && gone) Reset();

        var move = Vector3.Zero;
        Vector3? face = null;
        float turn = 7;
        switch (State)
        {
            case Phase.Dormant:
                if (inArena && !Player.Dead)
                {
                    Sfx.Play(Arena, "roar", GlobalPosition + Vector3.Up * 2, 6);
                    Enter(Phase.Intro);
                }
                break;
            case Phase.Intro:
                face = ToPlayer;
                if (T >= 1.4f) Enter(Phase.Approach);
                break;
            case Phase.Approach:
                face = ToPlayer;
                if (Distance > KeepDistance) move = ToPlayer.Normalized() * Speed * (Enraged ? 1.35f : 1);
                else if (Distance < KeepDistance * 0.6f && KeepDistance > 4) move = -ToPlayer.Normalized() * Speed;
                if (T > 0.3f && move != Vector3.Zero && GetRealVelocity().Length() < 0.5f) move = move.Rotated(Vector3.Up, _side * 1.3f);
                Think(dt, ref move);
                if (State == Phase.Approach && T >= (Enraged ? 0.3f : 0.6f) && Choose(Distance, Random.Randf()) is { } next)
                {
                    // Nunca o mesmo golpe três vezes seguidas.
                    if (next == Last && _repeats >= 1 && Choose(Distance, Random.Randf()) is { } other) next = other;
                    Begin(next);
                }
                break;
            case Phase.Windup:
                if (T < Windup * 0.7f) face = ToPlayer;
                turn = 5;
                Telegraph.SetProgress(T / Windup);
                if (T >= Windup)
                {
                    Enter(Phase.Active);
                    Telegraph.Visible = false;
                    Sfx.Play(Arena, "swing_heavy", GlobalPosition + Vector3.Up * 2, 6);
                }
                break;
            case Phase.Active:
                if (!_released) { _released = true; Release(); }
                Act(dt, ref move);
                if (State == Phase.Active && T >= Attack.Active) Enter(Phase.Recover);
                break;
            case Phase.Recover:
                if (T >= Attack.Recover * (Enraged ? 0.8f : 1)) Enter(Phase.Approach);
                break;
            case Phase.Stunned:
                if (T >= _stun) Enter(Phase.Approach);
                break;
        }

        if (face is { } direction && direction.LengthSquared() > 0.01f)
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-direction.X, -direction.Z), 1 - Mathf.Exp(-turn * dt)), 0);
        Velocity = new Vector3(move.X, IsOnFloor() ? 0 : Velocity.Y - 20 * dt, move.Z);
        MoveAndSlide();
        if (Telegraph.Visible) PlaceTelegraph();
        Animate(dt, new Vector2(move.X, move.Z).Length());
    }

    /// <summary>Onde fica a marca de aviso; por padrão, aos pés do boss e virada com ele.</summary>
    protected virtual void PlaceTelegraph()
    {
        Telegraph.GlobalPosition = new Vector3(GlobalPosition.X, Home.Y - 0.2f, GlobalPosition.Z);
        Telegraph.GlobalRotation = new Vector3(0, Rotation.Y, 0);
    }

    private void Animate(float dt, float speed)
    {
        _walk += dt * speed * 1.4f;
        float stride = Mathf.Min(speed / Mathf.Max(Speed, 0.1f), 1.2f);
        var pose = new BossPose
        {
            Lean = 0.05f, ArmLeft = 0.15f + Mathf.Sin(_walk) * 0.4f * stride, ArmRight = 0.15f - Mathf.Sin(_walk) * 0.4f * stride,
            Step = Mathf.Sin(_walk) * 0.6f * stride, Spread = 0.12f, Sharpness = 9,
            Offset = new Vector3(0, Mathf.Abs(Mathf.Sin(_walk)) * 0.06f * stride, 0),
        };
        float progress = State == Phase.Windup ? T / Windup : State == Phase.Active ? T / Mathf.Max(Attack.Active, 0.01f) : 0;
        switch (State)
        {
            case Phase.Intro:
                pose.ArmLeft = pose.ArmRight = 2.4f; pose.Head = -0.5f; pose.Lean = -0.2f; pose.Twist = Mathf.Sin(T * 28) * 0.05f;
                break;
            case Phase.Windup:
                pose.ArmLeft = pose.ArmRight = 1.2f + progress * 1.4f; pose.Lean = -0.25f * progress; pose.Sharpness = 12;
                if (progress > 0.75f) pose.Twist = Mathf.Sin(T * 60) * 0.03f; // tremor antes de soltar
                break;
            case Phase.Active:
                pose.ArmLeft = pose.ArmRight = 1.3f; pose.Lean = 0.45f; pose.Sharpness = 30;
                break;
            case Phase.Stunned:
                pose.ArmLeft = pose.ArmRight = 0; pose.Lean = 0.6f; pose.Head = 0.6f; pose.Twist = Mathf.Sin(T * 4) * 0.2f;
                break;
        }
        if (State != Phase.Dead) Pose(ref pose, progress);

        if (State == Phase.Dead)
        {
            Model.Rotation = Model.Rotation.Lerp(new Vector3(-1.5f, 0, 0.15f), 1 - Mathf.Exp(-2.5f * dt));
            if (T > 2.5f) Model.Position -= new Vector3(0, dt * 0.45f, 0);
            Model.Visible = T < 4.5f;
            return;
        }
        float blend = 1 - Mathf.Exp(-pose.Sharpness * dt);
        static void Turn(Node3D part, Vector3 target, float blend) => part.Rotation = part.Rotation.Lerp(target, blend);
        _offset = _offset.Lerp(pose.Offset, blend);
        Model.Rotation = new Vector3(Model.Rotation.X + pose.Spin * dt, 0, 0);
        if (pose.Spin == 0) Model.Rotation = new Vector3(Mathf.LerpAngle(Model.Rotation.X, 0, blend), 0, 0);
        // Gira em torno do centro do corpo (rolada), não dos pés.
        var center = new Vector3(0, Body.Height * 0.45f, 0);
        Model.Position = _offset + center - Model.Basis * center;
        Turn(Torso, new Vector3(pose.Lean + Mathf.Sin(Time.GetTicksMsec() * 0.002f) * 0.03f, pose.Twist, 0), blend);
        Turn(HeadPivot, new Vector3(pose.Head, 0, 0), blend);
        Turn(LeftArm, new Vector3(pose.ArmLeft, 0, -pose.Spread), blend);
        Turn(RightArm, new Vector3(pose.ArmRight, 0, pose.Spread), blend);
        Turn(LeftLeg, new Vector3(pose.Step, 0, 0), blend);
        Turn(RightLeg, new Vector3(-pose.Step, 0, 0), blend);
    }
}
