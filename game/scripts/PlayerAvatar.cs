using System.Collections.Generic;
using Godot;

namespace Labirinto;

/// <summary>
/// Pose do tronco e dos braços pedida pelo combate. Braços em Euler (X levanta para a frente,
/// Y varre na horizontal, Z abre para o lado); Grip gira a arma no punho; Twist e Lean no tronco.
/// </summary>
public readonly record struct UpperPose(Vector3 Right, Vector3 Left, Vector2 Grip, float Twist, float Lean, float Sharpness);

/// <summary>O corpo do herói em terceira pessoa: peças rígidas, passos, rolamento e rastro da lâmina.</summary>
public partial class PlayerAvatar : Node3D
{
    private const float Hips = 0.95f, WeaponScale = 1.3f;
    private Node3D _roll = null!, _model = null!, _body = null!, _head = null!, _leftArm = null!, _rightArm = null!, _leftLeg = null!, _rightLeg = null!, _grip = null!;
    private MeshInstance3D _weapon = null!;
    private float _walk, _time;

    // Rastro da lâmina: pares (base, ponta) dos últimos quadros.
    private readonly List<(Vector3 Base, Vector3 Tip, float Age)> _trail = new();
    private ImmediateMesh _trailMesh = null!;
    private Color _trailColor = new(1, 0.85f, 0.6f);

    /// <summary>Ponta da arma no mundo, para faíscas.</summary>
    public Vector3 WeaponPoint => _grip.GlobalTransform * new Vector3(0, 0.45f, 0);

    public override void _Ready()
    {
        // O rolamento gira tudo em volta do centro do corpo, não dos pés.
        _roll = new Node3D { Position = new Vector3(0, 0.55f, 0) };
        AddChild(_roll);
        _model = new Node3D { Position = new Vector3(0, -0.55f, 0) };
        _roll.AddChild(_model);
        Node3D Part(Node3D parent, string mesh, Vector3 at)
        {
            var pivot = new Node3D { Position = at };
            parent.AddChild(pivot);
            pivot.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh(mesh) });
            return pivot;
        }
        _body = Part(_model, "hero_body", new Vector3(0, Hips, 0));
        _head = Part(_body, "hero_head", new Vector3(0, 0.62f, 0));
        _leftArm = Part(_body, "hero_arm", new Vector3(-0.3f, 0.54f, 0));
        _rightArm = Part(_body, "hero_arm", new Vector3(0.3f, 0.54f, 0));
        _leftLeg = Part(_model, "hero_leg", new Vector3(-0.12f, Hips, 0));
        _rightLeg = Part(_model, "hero_leg", new Vector3(0.12f, Hips, 0));
        _grip = new Node3D { Position = new Vector3(0, -0.62f, -0.01f) };
        _rightArm.AddChild(_grip);
        _weapon = new MeshInstance3D { Mesh = AssetLibrary.GetMesh("weapon"), Scale = Vector3.One * WeaponScale };
        _grip.AddChild(_weapon);

        _trailMesh = new ImmediateMesh();
        AddChild(new MeshInstance3D
        {
            Mesh = _trailMesh,
            TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                VertexColorUseAsAlbedo = true,
                NoDepthTest = false,
            },
        });
    }

    public void SetWeapon(bool sword)
    {
        _weapon.Mesh = AssetLibrary.GetMesh(sword ? "weapon_sword" : "weapon");
        _trailColor = sword ? new Color(1, 0.95f, 0.55f) : new Color(1, 0.85f, 0.6f);
    }

    /// <param name="roll">Progresso do rolamento (0 a 1), ou negativo se não está rolando.</param>
    public void Animate(float dt, float speed, float roll, bool backstep, UpperPose? upper, bool swinging)
    {
        _time += dt;
        _walk += dt * Mathf.Min(speed, 10) * 1.55f;
        float stride = Mathf.Min(speed / 5f, 1.4f), swing = Mathf.Sin(_walk) * stride;
        bool rolling = roll >= 0;

        // Pernas, braços e tronco de caminhada; o combate substitui o tronco e os braços.
        float legLeft = swing * 0.75f, legRight = -swing * 0.75f, lean = 0.06f * stride + Mathf.Sin(_time * 1.8f) * 0.015f, twist = swing * 0.08f;
        var rightArm = new Vector3(0.3f - swing * 0.35f, 0, 0.12f);
        var leftArm = new Vector3(0.15f + swing * 0.45f, 0, -0.12f);
        var grip = Vector2.Zero;
        float bob = Mathf.Abs(Mathf.Sin(_walk)) * 0.045f * stride, sharpness = 14, rollAngle = 0, lift = 0;

        if (upper is { } pose)
        {
            rightArm = pose.Right;
            leftArm = pose.Left;
            grip = pose.Grip;
            twist = pose.Twist;
            lean = pose.Lean;
            sharpness = pose.Sharpness;
        }
        if (rolling)
        {
            // Encolhido, uma volta inteira para a frente, e se ergue no fim.
            float tuck = Mathf.Sin(Mathf.Clamp(roll / 0.85f, 0, 1) * Mathf.Pi);
            rollAngle = -Mathf.Tau * Mathf.SmoothStep(0.05f, 0.82f, roll);
            legLeft = legRight = 1.7f * tuck;
            leftArm = new Vector3(1.3f * tuck, 0, -0.3f);
            rightArm = new Vector3(1.2f * tuck + 0.3f, 0, 0.3f);
            lean = 0.9f * tuck;
            lift = -0.25f * tuck;
            sharpness = 40;
            bob = 0;
        }
        else if (backstep)
        {
            lean = -0.25f; legLeft = -0.5f; legRight = 0.3f; lift = 0.08f; sharpness = 30;
        }

        _roll.Rotation = new Vector3(rollAngle, 0, 0);
        _model.Position = _model.Position.Lerp(new Vector3(0, -0.55f + bob + lift, 0), 1 - Mathf.Exp(-25 * dt));
        float blend = 1 - Mathf.Exp(-sharpness * dt);
        static void Turn(Node3D part, Vector3 to, float blend) =>
            part.Quaternion = part.Quaternion.Normalized().Slerp(Quaternion.FromEuler(to), blend);
        Turn(_leftLeg, new Vector3(legLeft, 0, 0), blend);
        Turn(_rightLeg, new Vector3(legRight, 0, 0), blend);
        Turn(_body, new Vector3(lean, twist, 0), blend);
        Turn(_head, new Vector3(-lean * 0.6f, -twist * 0.7f, 0), blend);
        Turn(_rightArm, rightArm, blend);
        Turn(_leftArm, leftArm, blend);
        Turn(_grip, new Vector3(-Mathf.Pi / 2 + grip.X, grip.Y, 0), blend);

        UpdateTrail(dt, swinging);
    }

    private void UpdateTrail(float dt, bool swinging)
    {
        for (int i = _trail.Count - 1; i >= 0; i--)
        {
            var (b, t, age) = _trail[i];
            if ((age += dt) > 0.16f) _trail.RemoveAt(i);
            else _trail[i] = (b, t, age);
        }
        if (swinging)
        {
            var up = _grip.GlobalBasis.Y.Normalized();
            _trail.Add((_grip.GlobalPosition + up * 0.25f * WeaponScale, _grip.GlobalPosition + up * 0.68f * WeaponScale, 0));
        }
        _trailMesh.ClearSurfaces();
        if (_trail.Count < 2) return;
        _trailMesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        foreach (var (b, t, age) in _trail)
        {
            float alpha = (1 - age / 0.16f) * 0.75f;
            _trailMesh.SurfaceSetColor(_trailColor with { A = alpha * 0.25f });
            _trailMesh.SurfaceAddVertex(b);
            _trailMesh.SurfaceSetColor(_trailColor with { A = alpha });
            _trailMesh.SurfaceAddVertex(t);
        }
        _trailMesh.SurfaceEnd();
    }
}
