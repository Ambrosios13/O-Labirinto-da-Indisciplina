using System.Collections.Generic;
using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>Golpes, carga, bloqueio, parry e as poses do tronco do herói.</summary>
public partial class PlayerCombat : Node3D
{
    private enum State { Idle, Charging, Windup, Active, Recover, Stagger }

    public Player Player { get; set; } = null!;
    public const float CriticalDamage = 2.5f;

    private bool _sword, _afterRoll;
    /// <summary>Pedra de amolar: dano extra enquanto durar.</summary>
    public float Sharpened { get; private set; }
    public void Sharpen(float seconds) => Sharpened = seconds;
    private float _deflect;

    /// <summary>Com a Espada do Discernimento: mais dano e alcance.</summary>
    public bool HasSword
    {
        get => _sword;
        set
        {
            _sword = value;
            Player.Avatar.SetWeapon(value);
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
    public bool Charging => _state == State.Charging;
    /// <summary>A lâmina está cortando: liga o rastro.</summary>
    public bool Swinging => _state == State.Active || (_state == State.Recover && _time < 0.05f);
    /// <summary>Pose pedida ao corpo do herói; null deixa a caminhada mandar.</summary>
    public UpperPose? Upper { get; private set; }
    public float MoveFactor => Blocking || _state == State.Charging ? 0.5f : _state == State.Idle ? 1 : 0.7f;

    public void Reset()
    {
        _state = State.Idle;
        _queued = _blockHeld = false;
        _blockTime = -1;
        _combo = 0;
        _deflect = 0;
    }

    /// <summary>Aparou: a lâmina varre o golpe para o lado.</summary>
    public void Deflect()
    {
        _deflect = 0.38f;
        // Com o botão ainda segurado a guarda continua erguida, mas sem outra janela de aparar de graça.
        _blockTime = _blockHeld ? CombatRules.ParryWindow + 0.01f : -1;
        _queued = false;
        Enter(State.Idle);
    }

    public void PressAttack()
    {
        if (Blocking) return;
        // No fim do rolamento, o clique vira um golpe assim que ele termina.
        if (Player.Rolling) { _afterRoll = true; return; }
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
        if (held && !Player.Rolling && _state is State.Idle or State.Charging)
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
        _deflect = 0;
        Player.FaceCamera();
        Enter(State.Windup);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        _comboWindow -= dt;
        _deflect -= dt;
        Sharpened = Mathf.Max(0, Sharpened - dt);
        if (_afterRoll && !Player.Rolling)
        {
            _afterRoll = false;
            if (_state == State.Idle && !Blocking) Begin(CombatRules.Combo[0], false);
        }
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
        float damage = _attack.Damage * (HasSword ? Bosses.SwordDamage : 1) * (Sharpened > 0 ? 1.35f : 1);
        float range = _attack.Range + (HasSword ? Bosses.SwordRange : 0);
        foreach (var node in GetTree().GetNodesInGroup(Enemy.Group))
        {
            if (node is not IHittable enemy || enemy.Dead || _alreadyHit.Contains(node.GetInstanceId())) continue;
            var offset = (enemy.GlobalPosition - origin) with { Y = 0 };
            float distance = offset.Length();
            float radius = enemy.BodyRadius;
            if (distance > range + radius || (distance > 0.9f + radius && offset.Normalized().Dot(forward) < minimum)) continue;
            _alreadyHit.Add(node.GetInstanceId());
            // Inimigo desequilibrado por um parry: o próximo golpe é crítico.
            bool critical = enemy.Exposed;
            var at = enemy.GlobalPosition + Vector3.Up * 1.1f;
            enemy.TakeHit(critical ? damage * CriticalDamage : damage, offset.Normalized() * _attack.Knockback * (critical ? 1.6f : 1), _attack.Heavy || critical);
            if (critical)
            {
                Effects.Ring(Player.GetParent(), at, new Color("ff5040"));
                Effects.Burst(Player.GetParent(), at, new Color("ffe0a0"), 40, 9);
                Sfx.Play(Player, "parry", at, 2);
                Player.KickFov(-8);
            }
            Player.Shake(critical ? 0.7f : _attack.Heavy ? 0.5f : 0.28f);
            HitStop(critical ? 0.18f : _attack.Heavy ? 0.1f : 0.055f);
        }
    }

    /// <summary>Congela o tempo por um instante: é o que dá "peso" ao impacto.</summary>
    private void HitStop(float seconds)
    {
        if (DisplayServer.GetName() == "headless") return;
        Engine.TimeScale = 0.05;
        GetTree().CreateTimer(seconds, true, false, true).Timeout += () => Engine.TimeScale = 1;
    }

    // Poses do herói: braço direito, braço esquerdo, giro da arma no punho (X, Y), giro e inclinação do tronco.
    private static class Pose
    {
        private static UpperPose P(float rx, float ry, float rz, float lx, float ly, float lz, float gx, float gy, float twist, float lean, float sharp = 14) =>
            new(new Vector3(rx, ry, rz), new Vector3(lx, ly, lz), new Vector2(gx, gy), twist, lean, sharp);

        public static readonly UpperPose Block = P(1.35f, 0.65f, 0, 1.25f, -0.55f, 0, 0, 1.57f, 0.1f, 0.12f, 30);
        public static readonly UpperPose Deflect = P(1.55f, -1.5f, 0.2f, 0.6f, 0.4f, -0.5f, 0, 1.57f, -0.55f, -0.08f, 45);
        public static readonly UpperPose Stagger = P(-0.3f, 0, 0.9f, -0.2f, 0, -0.8f, 0, 0, 0.3f, -0.3f, 18);
        public static readonly UpperPose[] Windup =
        {
            P(1.45f, -1.35f, 0, 0.4f, 0.3f, -0.3f, 0, 1.4f, -0.5f, 0.05f, 30),
            P(1.45f, 1.1f, 0, 0.3f, 0, -0.5f, 0, -1.4f, 0.6f, 0.05f, 30),
            P(2.9f, 0, 0, 2.6f, 0.3f, 0, 0, 0, 0, -0.15f, 30),
            P(2.8f, -0.5f, 0.2f, 1.2f, 0.4f, -0.3f, 0, 0, -0.45f, -0.25f, 22),
        };
        public static readonly UpperPose[] Followthrough =
        {
            P(1.45f, 1.0f, 0, 0.2f, -0.2f, -0.4f, 0, 1.4f, 0.6f, 0.15f, 42),
            P(1.45f, -1.3f, 0, 0.6f, 0.5f, -0.3f, 0, -1.4f, -0.5f, 0.15f, 42),
            P(0.9f, 0, 0, 0.7f, 0, -0.2f, -0.9f, 0, 0, 0.35f, 42),
            P(0.7f, 0.6f, 0, 0.5f, 0, -0.4f, -0.9f, 0, 0.4f, 0.45f, 42),
        };
    }

    public override void _Process(double delta)
    {
        Upper = _deflect > 0 ? Pose.Deflect : _state switch
        {
            State.Charging when _time > 0.08f => Tremble(Pose.Windup[_time >= CombatRules.HoldForHeavy ? 3 : 0]),
            State.Windup => Pose.Windup[_swing],
            State.Active => Pose.Followthrough[_swing],
            State.Recover when _time < _attack.Recover * 0.4f => Pose.Followthrough[_swing] with { Sharpness = 11 },
            State.Stagger => Pose.Stagger,
            State.Idle when Blocking => _recoil > 0.5f ? Pose.Block with { Lean = -0.1f } : Pose.Block,
            _ => null,
        };
        _recoil = Mathf.MoveToward(_recoil, 0, (float)delta * 5);
    }

    /// <summary>Carga cheia: a arma treme na mão.</summary>
    private UpperPose Tremble(UpperPose pose) =>
        Charge >= 1 ? pose with { Right = pose.Right + new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, 0) * 0.05f } : pose;
}
