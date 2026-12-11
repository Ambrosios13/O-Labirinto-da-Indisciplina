using Godot;

namespace Labirinto;

public static class Effects
{
    /// <summary>Estouro de lascas no ponto de impacto.</summary>
    /// <summary>Poeira fina suspensa no ar, que acompanha o jogador.</summary>
    public static CpuParticles3D Dust()
    {
        return new CpuParticles3D
        {
            Amount = 260,
            Lifetime = 9,
            Preprocess = 9,
            LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(9, 2.5f, 9),
            Position = new Vector3(0, 2, 0),
            Direction = Vector3.Up,
            Spread = 180,
            Gravity = new Vector3(0, -0.01f, 0),
            InitialVelocityMin = 0.04f,
            InitialVelocityMax = 0.16f,
            ScaleAmountMin = 0.5f,
            ScaleAmountMax = 1.3f,
            ColorRamp = new Gradient
            {
                Offsets = new[] { 0f, 0.25f, 0.75f, 1f },
                Colors = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 1), new Color(1, 1, 1, 1), new Color(1, 1, 1, 0) },
            },
            Mesh = new QuadMesh
            {
                Size = new Vector2(0.022f, 0.022f),
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                    BillboardKeepScale = true,
                    VertexColorUseAsAlbedo = true,
                    AlbedoColor = new Color(0.85f, 0.8f, 1f, 0.4f),
                    AlbedoTexture = new GradientTexture2D
                    {
                        Width = 32,
                        Height = 32,
                        Fill = GradientTexture2D.FillEnum.Radial,
                        FillFrom = new Vector2(0.5f, 0.5f),
                        FillTo = new Vector2(0.5f, 0),
                        Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0) } },
                    },
                    DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha,
                    DistanceFadeMinDistance = 0.6f,
                    DistanceFadeMaxDistance = 2.5f,
                },
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>Anel de luz que se expande e some: parry e golpe crítico.</summary>
    public static void Ring(Node parent, Vector3 position, Color color)
    {
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = color,
        };
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.9f, OuterRadius = 1, Rings = 32, RingSegments = 4 },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = position,
            Scale = Vector3.One * 0.2f,
        };
        parent.AddChild(ring);
        var camera = ring.GetViewport().GetCamera3D();
        if (camera != null && camera.GlobalPosition.DistanceSquaredTo(position) > 0.01f)
            ring.LookAt(camera.GlobalPosition, Vector3.Up, true);
        ring.RotateObjectLocal(Vector3.Right, Mathf.Pi / 2); // deitado de frente para a câmera
        var tween = ring.CreateTween().SetParallel();
        tween.TweenProperty(ring, "scale", Vector3.One * 1.6f, 0.35).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(material, "albedo_color:a", 0f, 0.35);
        tween.Chain().TweenCallback(Callable.From(ring.QueueFree));
    }

    public static void Burst(Node parent, Vector3 position, Color color, int amount = 18, float speed = 5)
    {
        var particles = new CpuParticles3D
        {
            Mesh = new BoxMesh
            {
                Size = Vector3.One * 0.07f,
                Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = color },
            },
            OneShot = true,
            Explosiveness = 1,
            Amount = amount,
            Lifetime = 0.55,
            Direction = Vector3.Up,
            Spread = 110,
            InitialVelocityMin = speed * 0.4f,
            InitialVelocityMax = speed,
            Gravity = new Vector3(0, -14, 0),
            ScaleAmountMin = 0.4f,
            ScaleAmountMax = 1.5f,
        };
        parent.AddChild(particles);
        particles.GlobalPosition = position;
        particles.Emitting = true;
        particles.Finished += particles.QueueFree;
    }
}
