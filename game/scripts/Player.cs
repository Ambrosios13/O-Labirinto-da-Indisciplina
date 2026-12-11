using System;
using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>
/// Herói em terceira pessoa: câmera de ombro presa por uma mola, movimento relativo à câmera,
/// vida, fôlego, rolamento com invulnerabilidade e resposta aos golpes.
/// </summary>
public partial class Player : CharacterBody3D
{
    private const float WalkSpeed = 5f, RunSpeed = 9.5f, Gravity = 20f, MouseSensitivity = 0.0025f;
    public const uint WorldLayer = 1, PlayerLayer = 2, EnemyLayer = 4;
    private const float CameraDistance = 3.4f, ShoulderOffset = 0.55f, Fov = 72;
    private const float BackstepTime = 0.32f, BackstepSpeed = 8.5f;

    private Node3D _rig = null!, _pitchNode = null!;
    private SpringArm3D _arm = null!;
    private Camera3D _camera = null!;
    private float _yaw, _pitch = -0.22f;
    private float _staminaCooldown, _rollTime = -1, _rollLength, _invulnerable, _trauma, _bob, _fovKick;
    private bool _backstep;
    private Vector3 _rollDirection, _knock;
    // Efeitos de fora (bosses, poças): valem um quadro e são renovados por quem os causa.
    private float _slow = 1, _slowNext = 1, _rollBuffer, _airTime, _vigor;
    private Vector3 _pull, _pullNext;
    /// <summary>Lentidão aplicada neste quadro (1 = normal).</summary>
    public float SlowFactor => _slow;
    public float MaxHealth => CombatRules.MaxHealth;

    public PlayerCombat Combat { get; private set; } = null!;
    public PlayerAvatar Avatar { get; private set; } = null!;
    public float Health { get; private set; } = CombatRules.MaxHealth;
    public float Stamina { get; private set; } = CombatRules.MaxStamina;
    /// <summary>1 logo após levar dano; some em seguida. Usado pela tela.</summary>
    public float DamageFlash { get; private set; }
    public bool Dead => Health <= 0;
    public bool Invulnerable => _invulnerable > 0;
    public bool Rolling => _rollTime >= 0;
    /// <summary>Para onde o corpo do herói está virado (não a câmera).</summary>
    public Vector3 Forward => -GlobalBasis.Z;
    public Camera3D Camera => _camera;

    public event Action? Died;
    /// <summary>Aparou um golpe: a tela e o goblin reagem.</summary>
    public event Action? Parried;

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
        Avatar = new PlayerAvatar();
        AddChild(Avatar);
        // Lanterna do herói: garante leitura do espaço longe das luminárias.
        AddChild(new OmniLight3D { Position = new Vector3(0.5f, 2.5f, -0.6f), OmniRange = 8, LightEnergy = 0.9f, LightColor = new Color("ffd9a8"), OmniAttenuation = 1.5f, ShadowEnabled = true, ShadowBias = 0.06f });

        // Câmera: fora da hierarquia de rotação do corpo, segue só a posição.
        _rig = new Node3D { TopLevel = true };
        AddChild(_rig);
        _pitchNode = new Node3D { Position = new Vector3(0, 1.6f, 0) };
        _rig.AddChild(_pitchNode);
        _arm = new SpringArm3D { SpringLength = CameraDistance, CollisionMask = WorldLayer, Margin = 0.3f, Shape = new SphereShape3D { Radius = 0.25f } };
        _pitchNode.AddChild(_arm);
        _camera = new Camera3D { Fov = Fov, Far = 220, Current = true, HOffset = ShoulderOffset };
        _arm.AddChild(_camera);
        _camera.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            // Prioridade mínima: o contorno vem antes das transparências, para não apagá-las.
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ink.gdshader"), RenderPriority = -128 },
            CustomAabb = new Aabb(new Vector3(-1000, -1000, -1000), new Vector3(2000, 2000, 2000)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        Combat = new PlayerCombat { Player = this };
        AddChild(Combat);
        FloorSnapLength = 0.4f;
        if (DisplayServer.GetName() != "headless") Input.MouseMode = Input.MouseModeEnum.Captured;
        PlaceCamera(1);
    }

    public void Teleport(Vector3 position, float yaw)
    {
        Position = position;
        Look(yaw, -0.22f);
        Velocity = Vector3.Zero;
        _knock = Vector3.Zero;
        _rollTime = -1;
        ResetPhysicsInterpolation();
        if (IsInsideTree()) PlaceCamera(1);
    }

    public void Restore()
    {
        Health = CombatRules.MaxHealth;
        Stamina = CombatRules.MaxStamina;
        DamageFlash = 0;
        _invulnerable = 0;
        Combat.Reset();
    }

    /// <summary>Aponta câmera e corpo na mesma direção.</summary>
    public void Look(float yaw, float pitch)
    {
        _yaw = yaw;
        _pitch = pitch;
        Rotation = new Vector3(0, yaw, 0);
        if (IsInsideTree()) PlaceCamera(1);
    }

    /// <summary>Vira o corpo para onde a câmera olha (ao atacar ou bloquear).</summary>
    public void FaceCamera() => Rotation = new Vector3(0, _yaw, 0);

    /// <summary>Deixa o jogador mais lento neste quadro (poça, bocejo).</summary>
    public void Slow(float factor) => _slowNext = Mathf.Min(_slowNext, factor);
    /// <summary>Arrasta o jogador neste quadro (sucção do Devorador).</summary>
    public void Pull(Vector3 velocity) => _pullNext += velocity with { Y = 0 };

    /// <summary>Dano contínuo, sem empurrão nem bloqueio (ácido). O rolamento protege.</summary>
    public void Drain(float damage)
    {
        if (Dead || Invulnerable) return;
        Health = Mathf.Max(0, Health - damage);
        DamageFlash = Mathf.Max(DamageFlash, 0.35f);
        if (Dead) Died?.Invoke();
    }

    public void Heal(float amount)
    {
        if (Dead) return;
        Health = Mathf.Min(MaxHealth, Health + amount);
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up, new Color("8cff9a"), 24, 3);
    }

    /// <summary>Elixir: fôlego cheio e recuperação muito mais rápida por um tempo.</summary>
    public void Invigorate(float seconds)
    {
        Stamina = CombatRules.MaxStamina;
        _vigor = seconds;
    }
    public float Vigor => _vigor;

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
                // O momento mais caprichado do combate: tempo lento, faíscas, anel de luz e a lâmina desviando o golpe.
                var spark = Avatar.WeaponPoint;
                Sfx.Play(this, "parry", null, 4);
                Sfx.Play(this, "clang");
                Effects.Burst(GetParent(), spark, new Color("fff2a0"), 60, 10);
                Effects.Burst(GetParent(), spark, new Color("ffffff"), 20, 4);
                Effects.Ring(GetParent(), spark, new Color("ffd060"));
                Combat.Deflect();
                Shake(0.35f);
                KickFov(-12);
                SlowMotion(0.2f, 0.45f);
                Parried?.Invoke();
                break;
            case HitOutcome.Blocked:
                Sfx.Play(this, "block");
                Effects.Burst(GetParent(), Avatar.WeaponPoint, new Color("c8d0e0"), 12, 4);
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

    private void SlowMotion(float scale, float seconds)
    {
        if (DisplayServer.GetName() == "headless") return;
        Engine.TimeScale = scale;
        GetTree().CreateTimer(seconds, true, false, true).Timeout += () => Engine.TimeScale = 1;
    }

    /// <summary>Rolamento na direção dada (invulnerável no começo). Sem direção, um passo rápido para trás.</summary>
    public bool Dodge(Vector3 direction)
    {
        // Encadeia: no fim de um rolamento já dá para começar outro.
        bool chaining = Rolling && _rollTime / _rollLength > 0.78f;
        if (Dead || (Rolling && !chaining) || _airTime > 0.15f || !SpendStamina(CombatRules.DodgeStamina * (direction.LengthSquared() > 0.01f ? 1 : 0.6f))) return false;
        _rollBuffer = 0;
        _backstep = direction.LengthSquared() <= 0.01f;
        _rollDirection = _backstep ? -(Forward with { Y = 0 }).Normalized() : (direction with { Y = 0 }).Normalized();
        _rollLength = _backstep ? BackstepTime : CombatRules.DodgeDuration;
        _rollTime = 0;
        _invulnerable = _backstep ? 0.2f : CombatRules.DodgeInvulnerability;
        if (!_backstep) Rotation = new Vector3(0, Mathf.Atan2(-_rollDirection.X, -_rollDirection.Z), 0);
        Combat.Reset();
        Sfx.Play(this, "dodge");
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up * 0.2f, new Color("8a7d6c"), 14, 2.5f);
        if (!_backstep) KickFov(5);
        return true;
    }

    private Vector3 InputDirection()
    {
        float x = Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left);
        float z = Axis(Key.S, Key.Down) - Axis(Key.W, Key.Up);
        return (new Basis(Vector3.Up, _yaw) * new Vector3(x, 0, z)).Normalized();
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
                // Apertou cedo demais (no meio de outro rolamento): guarda o pedido por um instante.
                if (!Dodge(InputDirection())) _rollBuffer = 0.25f;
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
                _yaw -= motion.Relative.X * MouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * MouseSensitivity, -1.15f, 0.75f);
                break;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _invulnerable -= dt;
        _vigor -= dt;
        (_slow, _slowNext) = (_slowNext, 1);
        (_pull, _pullNext) = (_pullNext, Vector3.Zero);
        _airTime = IsOnFloor() ? 0 : _airTime + dt;
        if (_rollBuffer > 0 && (_rollBuffer -= dt) > 0 && ControlsEnabled && Stamina >= 1) Dodge(InputDirection());
        if ((_staminaCooldown -= dt) <= 0 && !Combat.Blocking && !Rolling)
            Stamina = Mathf.Min(CombatRules.MaxStamina, Stamina + CombatRules.StaminaRegen * (_vigor > 0 ? 2.5f : 1) * dt);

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
            speed *= Combat.MoveFactor * _slow;
        }

        var velocity = Velocity;
        var wanted = direction * speed;
        float accel = 70;
        if (Rolling)
        {
            _rollTime += dt;
            float progress = _rollTime / _rollLength;
            // Velocidade cheia em dois terços do rolamento e freada no fim: uns 4,5 m, firme e legível.
            float curve = 1 - Mathf.SmoothStep(0.62f, 1, progress) * 0.85f;
            wanted = _rollDirection * (_backstep ? BackstepSpeed * (1 - progress) : CombatRules.DodgeSpeed * curve * Mathf.Lerp(1, _slow, 0.5f));
            accel = 400;
            if (progress >= 1)
            {
                _rollTime = -1;
                if (!_backstep) Effects.Burst(GetParent(), GlobalPosition + Vector3.Up * 0.15f, new Color("8a7d6c"), 10, 2);
            }
        }
        else
        {
            // O corpo vira para onde anda; atacando ou bloqueando, encara a câmera.
            float? face = null;
            if (Combat.Blocking || Combat.Charging) face = _yaw;
            else if (!Combat.Busy && direction.LengthSquared() > 0.01f) face = Mathf.Atan2(-direction.X, -direction.Z);
            if (face is { } yaw) Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, yaw, 1 - Mathf.Exp(-14 * dt)), 0);
        }
        var horizontal = new Vector3(velocity.X - _knock.X, 0, velocity.Z - _knock.Z).MoveToward(wanted, accel * dt);
        _knock = _knock.MoveToward(Vector3.Zero, 30 * dt);
        velocity.X = horizontal.X + _knock.X + _pull.X;
        velocity.Z = horizontal.Z + _knock.Z + _pull.Z;
        velocity.Y = IsOnFloor() ? 0 : velocity.Y - Gravity * dt;
        Velocity = velocity;
        MoveAndSlide();
    }

    private void PlaceCamera(float blend)
    {
        var from = _rig.GlobalPosition;
        var to = GlobalPosition;
        // Segue rápido na horizontal e suave na vertical (degraus e quedas não sacodem).
        _rig.GlobalPosition = new Vector3(Mathf.Lerp(from.X, to.X, Mathf.Min(1, blend * 1.6f)), Mathf.Lerp(from.Y, to.Y, blend), Mathf.Lerp(from.Z, to.Z, Mathf.Min(1, blend * 1.6f)));
        _rig.Rotation = new Vector3(0, _yaw, 0);
        _pitchNode.Rotation = new Vector3(_pitch, 0, 0);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        DamageFlash = Mathf.MoveToward(DamageFlash, 0, dt * 1.8f);
        _trauma = Mathf.MoveToward(_trauma, 0, dt * 2.4f);
        _fovKick = Mathf.MoveToward(_fovKick, 0, dt * 30);
        PlaceCamera(1 - Mathf.Exp(-12 * dt));

        float speed = IsOnFloor() ? new Vector2(Velocity.X, Velocity.Z).Length() : 0;
        float previous = _bob;
        if (speed > 0.5f && !Rolling) _bob += dt * speed * 1.55f;
        // Um passo a cada meio ciclo da passada.
        if (Mathf.FloorToInt(previous / Mathf.Pi) != Mathf.FloorToInt(_bob / Mathf.Pi)) Sfx.Play(this, "step", null, -16);

        Avatar.Animate(dt, Rolling ? 0 : speed, Rolling && !_backstep ? _rollTime / _rollLength : -1, Rolling && _backstep, Combat.Upper, Combat.Swinging);
        // Encostado numa parede, a câmera chega perto: esconde o corpo para não tapar a visão.
        Avatar.Visible = _arm.GetHitLength() > 0.8f;

        float shake = _trauma * _trauma;
        _camera.HOffset = ShoulderOffset * Mathf.Clamp(_arm.GetHitLength() / CameraDistance, 0.3f, 1) + (float)GD.RandRange(-1.0, 1.0) * shake * 0.09f;
        _camera.VOffset = (float)GD.RandRange(-1.0, 1.0) * shake * 0.09f;
        _camera.Rotation = new Vector3(0, 0, (float)GD.RandRange(-1.0, 1.0) * shake * 0.03f);
        _camera.Fov = Fov + _fovKick;
    }

    private static float Axis(Key main, Key alternative) =>
        Input.IsPhysicalKeyPressed(main) || Input.IsPhysicalKeyPressed(alternative) ? 1 : 0;
}
