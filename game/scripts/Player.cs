using System;
using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>Controlador em primeira pessoa: movimento, vida, fôlego, esquiva e resposta aos golpes.</summary>
public partial class Player : CharacterBody3D
{
    private const float WalkSpeed = 5f, RunSpeed = 9.5f, Gravity = 20f, MouseSensitivity = 0.0025f;
    public const uint WorldLayer = 1, PlayerLayer = 2, EnemyLayer = 4;
    private const float EyeHeight = 1.65f;

    private Camera3D _camera = null!;
    private float _staminaCooldown, _dodgeTime, _invulnerable, _trauma, _bob, _fovKick, _roll;
    private Vector3 _dodgeDirection, _knock;

    public PlayerCombat Combat { get; private set; } = null!;
    public float Health { get; private set; } = CombatRules.MaxHealth;
    public float Stamina { get; private set; } = CombatRules.MaxStamina;
    /// <summary>1 logo após levar dano; some em seguida. Usado pela tela.</summary>
    public float DamageFlash { get; private set; }
    public bool Dead => Health <= 0;
    public bool Invulnerable => _invulnerable > 0;
    public Vector3 Forward => -GlobalBasis.Z;
    public Camera3D Camera => _camera;

    public event Action? Died;

    private bool _controls = true;
    public bool ControlsEnabled
    {
        get => _controls;
        set
        {
            _controls = value;
            if (!value) Combat?.Reset();
        }
    }
    /// <summary>Usado pelo teste automatizado: anda sozinho até este ponto.</summary>
    public Vector3? AutopilotTarget { get; set; }

    public override void _Ready()
    {
        AddChild(Effects.Dust());
        CollisionLayer = PlayerLayer;
        CollisionMask = WorldLayer | EnemyLayer;
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = 0.4f, Height = 1.8f },
            Position = new Vector3(0, 0.9f, 0),
        });
        _camera = new Camera3D { Position = new Vector3(0, EyeHeight, 0), Fov = 82, Far = 220, Current = true };
        AddChild(_camera);
        // Lanterna do jogador: garante leitura do espaço longe das luminárias.
        _camera.AddChild(new OmniLight3D { Position = new Vector3(0.3f, 0.2f, 0.2f), OmniRange = 18, LightEnergy = 1.6f, LightColor = new Color("ffd9a8"), OmniAttenuation = 1.2f });
        _camera.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            // Prioridade mínima: o contorno vem antes das transparências, para não apagá-las.
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ink.gdshader"), RenderPriority = -128 },
            CustomAabb = new Aabb(new Vector3(-1000, -1000, -1000), new Vector3(2000, 2000, 2000)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        Combat = new PlayerCombat { Player = this };
        _camera.AddChild(Combat);
        FloorSnapLength = 0.4f;
        if (DisplayServer.GetName() != "headless") Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public void Teleport(Vector3 position, float yaw)
    {
        Position = position;
        Rotation = new Vector3(0, yaw, 0);
        _camera.Rotation = Vector3.Zero;
        Velocity = Vector3.Zero;
        _knock = Vector3.Zero;
        _dodgeTime = 0;
        ResetPhysicsInterpolation();
    }

    public void Restore()
    {
        Health = CombatRules.MaxHealth;
        Stamina = CombatRules.MaxStamina;
        DamageFlash = 0;
        _invulnerable = 0;
        Combat.Reset();
    }

    public void Look(float yaw, float pitch)
    {
        Rotation = new Vector3(0, yaw, 0);
        _camera.Rotation = new Vector3(pitch, 0, 0);
    }

    public bool SpendStamina(float amount)
    {
        if (Stamina < 1) return false; // basta ter algum fôlego: o último golpe sempre sai
        Stamina = Mathf.Max(0, Stamina - amount);
        _staminaCooldown = CombatRules.StaminaDelay;
        return true;
    }

    public void Shake(float amount) => _trauma = Mathf.Min(1, _trauma + amount);
    public void KickFov(float amount) => _fovKick = amount;

    /// <summary>Um inimigo acertou (ou tentou acertar) o jogador.</summary>
    public HitOutcome ReceiveHit(float damage, Vector3 from, bool unblockable = false)
    {
        if (Dead) return HitOutcome.Dodged;
        var toAttacker = (from - GlobalPosition) with { Y = 0 };
        bool front = toAttacker.Normalized().Dot((Forward with { Y = 0 }).Normalized()) > 0.35f;
        var result = CombatRules.Resolve(damage, Combat.BlockAge, front, Invulnerable, Stamina, unblockable);
        if (result.Outcome == HitOutcome.Dodged) return result.Outcome;

        Stamina = Mathf.Max(0, Stamina - result.StaminaCost);
        if (result.StaminaCost > 0) _staminaCooldown = CombatRules.StaminaDelay;
        Health = Mathf.Max(0, Health - result.Damage);
        var push = -toAttacker.Normalized();
        switch (result.Outcome)
        {
            case HitOutcome.Parried:
                Sfx.Play(this, "parry");
                Effects.Burst(GetParent(), _camera.GlobalPosition + Forward * 0.9f, new Color("fff2a0"), 30, 6);
                Shake(0.3f);
                break;
            case HitOutcome.Blocked:
                Sfx.Play(this, "block");
                Effects.Burst(GetParent(), _camera.GlobalPosition + Forward * 0.8f, new Color("c8d0e0"), 12, 4);
                Combat.Recoil();
                _knock = push * 3;
                Shake(0.35f);
                break;
            default:
                Sfx.Play(this, "hurt");
                DamageFlash = 1;
                _knock = push * 6;
                Shake(0.7f);
                if (result.Outcome == HitOutcome.GuardBroken) Combat.Stagger(0.7f);
                break;
        }
        if (Dead) Died?.Invoke();
        return result.Outcome;
    }

    /// <summary>Esquiva curta, com instante de invulnerabilidade. Sem direção, vai para trás.</summary>
    public bool Dodge(Vector3 direction)
    {
        if (Dead || _dodgeTime > 0 || !IsOnFloor() || !SpendStamina(CombatRules.DodgeStamina)) return false;
        _dodgeDirection = direction.LengthSquared() > 0.01f ? direction.Normalized() : -(Forward with { Y = 0 }).Normalized();
        _dodgeTime = CombatRules.DodgeDuration;
        _invulnerable = CombatRules.DodgeInvulnerability;
        _roll = -_dodgeDirection.Dot(GlobalBasis.X) * 0.07f;
        Combat.Reset();
        Sfx.Play(this, "dodge");
        return true;
    }

    private Vector3 InputDirection()
    {
        float x = Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left);
        float z = Axis(Key.S, Key.Down) - Axis(Key.W, Key.Up);
        return (GlobalBasis * new Vector3(x, 0, z)).Normalized();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        bool captured = Input.MouseMode == Input.MouseModeEnum.Captured;
        switch (@event)
        {
            case InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape }:
                Input.MouseMode = Input.MouseModeEnum.Visible;
                Combat.Reset();
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Space } when ControlsEnabled:
                Dodge(InputDirection());
                break;
            case InputEventMouseButton { Pressed: true } when !captured:
                Input.MouseMode = Input.MouseModeEnum.Captured;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } left when ControlsEnabled:
                if (left.Pressed) Combat.PressAttack(); else Combat.ReleaseAttack();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } right when ControlsEnabled:
                Combat.SetBlocking(right.Pressed);
                break;
            case InputEventMouseMotion motion when ControlsEnabled && captured:
                RotateY(-motion.Relative.X * MouseSensitivity);
                var rotation = _camera.Rotation;
                rotation.X = Mathf.Clamp(rotation.X - motion.Relative.Y * MouseSensitivity, -1.45f, 1.45f);
                _camera.Rotation = rotation;
                break;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _invulnerable -= dt;
        if ((_staminaCooldown -= dt) <= 0 && !Combat.Blocking)
            Stamina = Mathf.Min(CombatRules.MaxStamina, Stamina + CombatRules.StaminaRegen * dt);

        var direction = Vector3.Zero;
        float speed = WalkSpeed;
        if (AutopilotTarget is { } target)
        {
            var offset = new Vector3(target.X - Position.X, 0, target.Z - Position.Z);
            if (offset.Length() < 0.6f) AutopilotTarget = null;
            else direction = offset.Normalized();
            speed = 11;
        }
        else if (ControlsEnabled)
        {
            direction = InputDirection();
            if (Input.IsPhysicalKeyPressed(Key.Shift)) speed = RunSpeed;
            speed *= Combat.MoveFactor;
        }

        var velocity = Velocity;
        var wanted = direction * speed;
        if (_dodgeTime > 0)
        {
            _dodgeTime -= dt;
            wanted = _dodgeDirection * CombatRules.DodgeSpeed;
        }
        // Aceleração curta: responde na hora, sem parecer deslizar.
        var horizontal = new Vector3(velocity.X - _knock.X, 0, velocity.Z - _knock.Z).MoveToward(wanted, (_dodgeTime > 0 ? 400 : 70) * dt);
        _knock = _knock.MoveToward(Vector3.Zero, 30 * dt);
        velocity.X = horizontal.X + _knock.X;
        velocity.Z = horizontal.Z + _knock.Z;
        velocity.Y = IsOnFloor() ? 0 : velocity.Y - Gravity * dt;
        Velocity = velocity;
        MoveAndSlide();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        DamageFlash = Mathf.MoveToward(DamageFlash, 0, dt * 1.8f);
        _trauma = Mathf.MoveToward(_trauma, 0, dt * 2.4f);
        _fovKick = Mathf.MoveToward(_fovKick, 0, dt * 30);
        _roll = Mathf.MoveToward(_roll, 0, dt * 0.4f);

        float speed = IsOnFloor() ? new Vector2(Velocity.X, Velocity.Z).Length() : 0;
        float previous = _bob;
        if (speed > 0.5f && _dodgeTime <= 0) _bob += dt * speed * 1.15f;
        // Um passo a cada meio ciclo do balanço da cabeça.
        if (Mathf.FloorToInt(previous / Mathf.Pi) != Mathf.FloorToInt(_bob / Mathf.Pi)) Sfx.Play(this, "step", null, -16);

        float shake = _trauma * _trauma;
        _camera.Position = new Vector3(0, EyeHeight + Mathf.Abs(Mathf.Sin(_bob)) * Mathf.Min(speed, 9) * 0.006f, 0);
        _camera.HOffset = (float)GD.RandRange(-1.0, 1.0) * shake * 0.09f;
        _camera.VOffset = (float)GD.RandRange(-1.0, 1.0) * shake * 0.09f;
        _camera.Rotation = _camera.Rotation with { Z = _roll + (float)GD.RandRange(-1.0, 1.0) * shake * 0.03f };
        _camera.Fov = 82 + _fovKick;
    }

    private static float Axis(Key main, Key alternative) =>
        Input.IsPhysicalKeyPressed(main) || Input.IsPhysicalKeyPressed(alternative) ? 1 : 0;
}
