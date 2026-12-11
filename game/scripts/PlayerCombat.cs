using System.Collections.Generic;
using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>Golpes, carga, bloqueio e a animação da arma na tela. Filho da câmera.</summary>
public partial class PlayerCombat : Node3D
{
    private enum State { Idle, Charging, Windup, Active, Recover, Stagger }

    public Player Player { get; set; } = null!;

    private Node3D _weapon = null!;
    private MeshInstance3D _blade = null!;
    private bool _sword;

    /// <summary>Com a Espada do Discernimento: mais dano e alcance.</summary>
    public bool HasSword
    {
        get => _sword;
        set
        {
            _sword = value;
            _blade.Mesh = AssetLibrary.GetMesh(value ? "weapon_sword" : "weapon");
        }
    }
    private State _state;
    private Attack _attack = CombatRules.Combo[0];
    private float _time, _comboWindow, _blockTime = -1, _recoil;
    private int _combo, _swing;
    private bool _queued, _blockHeld;
    private readonly HashSet<ulong> _alreadyHit = new();

    public bool Blocking => _blockTime >= 0;
    public float BlockAge => _blockTime;
    public float Charge => _state == State.Charging ? Mathf.Clamp((_time - CombatRules.HoldForHeavy) / (CombatRules.MaxCharge - CombatRules.HoldForHeavy), 0, 1) : 0;
    public bool Busy => _state != State.Idle;
    public float MoveFactor => Blocking || _state == State.Charging ? 0.5f : _state == State.Idle ? 1 : 0.7f;

    public override void _Ready()
    {
        _weapon = new Node3D();
        AddChild(_weapon);
        _weapon.Scale = Vector3.One * 0.8f;
        _blade = new MeshInstance3D { Mesh = AssetLibrary.GetMesh("weapon"), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _weapon.AddChild(_blade);
        var (position, rotation) = Pose.Idle;
        _weapon.Position = position;
        _weapon.Rotation = rotation;
    }

    public void Reset()
    {
        _state = State.Idle;
        _queued = _blockHeld = false;
        _blockTime = -1;
        _combo = 0;
    }

    public void PressAttack()
    {
        if (Blocking) return;
        if (_state == State.Idle) Enter(State.Charging);
        else if (_state is State.Active or State.Recover) _queued = true; // guarda o próximo golpe
    }

    public void ReleaseAttack()
    {
        if (_state != State.Charging) return;
        bool heavy = _time >= CombatRules.HoldForHeavy;
        Begin(heavy ? CombatRules.Heavy : CombatRules.Combo[_comboWindow > 0 ? _combo % CombatRules.Combo.Length : 0], heavy);
    }

    public void SetBlocking(bool held)
    {
        _blockHeld = held;
        // Bloquear cancela a carga, mas não um golpe já em andamento.
        if (held && _state is State.Idle or State.Charging)
        {
            _state = State.Idle;
            _blockTime = 0;
        }
        if (!held) _blockTime = -1;
    }

    public void Recoil() => _recoil = 1;

    public void Stagger(float duration)
    {
        _blockTime = -1;
        _queued = false;
        Enter(State.Stagger);
        _time = -duration + 0.3f;
    }

    private void Enter(State state)
    {
        _state = state;
        _time = 0;
    }

    private void Begin(Attack attack, bool heavy)
    {
        if (!Player.SpendStamina(attack.Stamina))
        {
            Enter(State.Idle);
            return;
        }
        _attack = attack;
        _swing = heavy ? 3 : System.Array.IndexOf(CombatRules.Combo, attack);
        _combo = heavy ? 0 : _swing + 1;
        _alreadyHit.Clear();
        Enter(State.Windup);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        _comboWindow -= dt;
        if (Blocking) _blockTime += dt;

        switch (_state)
        {
            case State.Windup when _time >= _attack.Windup:
                Enter(State.Active);
                Sfx.Play(this, _attack.Heavy ? "swing_heavy" : "swing");
                if (_attack.Heavy) Player.KickFov(7);
                break;
            case State.Active:
                Strike();
                if (_time >= _attack.Active) Enter(State.Recover);
                break;
            case State.Recover:
                // A recuperação pode ser emendada no próximo golpe da sequência.
                if (_queued && _time >= _attack.Recover * 0.45f && _combo is > 0 and < 3)
                {
                    _queued = false;
                    Begin(CombatRules.Combo[_combo], false);
                }
                else if (_time >= _attack.Recover)
                {
                    _comboWindow = 0.35f;
                    _queued = false;
                    Enter(State.Idle);
                    if (_blockHeld) _blockTime = 0;
                }
                break;
            case State.Stagger when _time >= 0.3f:
                Enter(State.Idle);
                if (_blockHeld) _blockTime = 0;
                break;
        }
    }

    /// <summary>Acerta todo inimigo à frente, dentro do alcance, uma vez por golpe.</summary>
    private void Strike()
    {
        var origin = Player.GlobalPosition;
        var forward = (Player.Forward with { Y = 0 }).Normalized();
        float minimum = Mathf.Cos(Mathf.DegToRad(_attack.ArcDegrees / 2));
        float damage = _attack.Damage * (HasSword ? Bosses.SwordDamage : 1);
        float range = _attack.Range + (HasSword ? Bosses.SwordRange : 0);
        foreach (var node in GetTree().GetNodesInGroup(Enemy.Group))
        {
            if (node is not IHittable enemy || enemy.Dead || _alreadyHit.Contains(node.GetInstanceId())) continue;
            var offset = (enemy.GlobalPosition - origin) with { Y = 0 };
            float distance = offset.Length();
            float radius = enemy.BodyRadius;
            if (distance > range + radius || (distance > 0.9f + radius && offset.Normalized().Dot(forward) < minimum)) continue;
            _alreadyHit.Add(node.GetInstanceId());
            enemy.TakeHit(damage, offset.Normalized() * _attack.Knockback, _attack.Heavy);
            Player.Shake(_attack.Heavy ? 0.5f : 0.28f);
            HitStop(_attack.Heavy ? 0.1f : 0.055f);
        }
    }

    /// <summary>Congela o tempo por um instante: é o que dá "peso" ao impacto.</summary>
    private void HitStop(float seconds)
    {
        if (DisplayServer.GetName() == "headless") return;
        Engine.TimeScale = 0.05;
        GetTree().CreateTimer(seconds, true, false, true).Timeout += () => Engine.TimeScale = 1;
    }

    // Poses da arma (posição e rotação relativas à câmera).
    private static class Pose
    {
        public static readonly (Vector3, Vector3) Idle = (new(0.36f, -0.42f, -0.6f), new(-0.35f, 0.25f, -0.3f));
        public static readonly (Vector3, Vector3) Block = (new(0.02f, -0.18f, -0.42f), new(-0.1f, 0.2f, 1.35f));
        public static readonly (Vector3, Vector3) Stagger = (new(0.42f, -0.55f, -0.5f), new(-0.9f, 0.4f, -0.9f));
        public static readonly (Vector3, Vector3)[] Windup =
        {
            (new(0.46f, -0.14f, -0.5f), new(0.15f, -0.4f, -1.15f)),
            (new(-0.3f, -0.18f, -0.5f), new(0.1f, 0.7f, 1.25f)),
            (new(0.18f, 0.04f, -0.42f), new(1.0f, 0.1f, -0.25f)),
            (new(0.42f, 0.0f, -0.4f), new(0.8f, -0.4f, -0.9f)),
        };
        public static readonly (Vector3, Vector3)[] Followthrough =
        {
            (new(-0.28f, -0.36f, -0.62f), new(-0.9f, 0.7f, 1.25f)),
            (new(0.4f, -0.34f, -0.62f), new(-0.8f, -0.5f, -1.2f)),
            (new(0.1f, -0.46f, -0.68f), new(-1.65f, 0.15f, 0.05f)),
            (new(-0.3f, -0.45f, -0.62f), new(-1.5f, 0.8f, 0.9f)),
        };
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _recoil = Mathf.MoveToward(_recoil, 0, dt * 5);
        (Vector3 position, Vector3 rotation) pose = Pose.Idle;
        float sharpness = 14;
        switch (_state)
        {
            case State.Charging:
                if (_time > 0.08f) pose = Pose.Windup[_time >= CombatRules.HoldForHeavy ? 3 : 0];
                if (Charge >= 1) pose.position += new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, 0) * 0.012f;
                break;
            case State.Windup:
                pose = Pose.Windup[_swing];
                sharpness = 30;
                break;
            case State.Active:
                pose = Pose.Followthrough[_swing];
                sharpness = 40;
                break;
            case State.Recover:
                pose = _time < _attack.Recover * 0.4f ? Pose.Followthrough[_swing] : Pose.Idle;
                sharpness = 11;
                break;
            case State.Stagger:
                pose = Pose.Stagger;
                break;
            case State.Idle when Blocking:
                pose = Pose.Block;
                sharpness = 30;
                break;
        }
        pose.position.Z += _recoil * 0.12f;
        float blend = 1 - Mathf.Exp(-sharpness * dt);
        _weapon.Position = _weapon.Position.Lerp(pose.position, blend);
        _weapon.Quaternion = _weapon.Quaternion.Normalized().Slerp(Quaternion.FromEuler(pose.rotation), blend);
        _weapon.Scale = Vector3.One * 0.8f;
    }
}
