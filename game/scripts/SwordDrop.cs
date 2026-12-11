using System;
using Godot;

namespace Labirinto;

/// <summary>A Espada do Discernimento no chão da arena. Pegue encostando nela.</summary>
public partial class SwordDrop : Node3D
{
    public Player Player { get; set; } = null!;
    public event Action? Collected;
    private Node3D _spin = null!;
    private float _age;
    private bool _taken;

    public override void _Ready()
    {
        _spin = new Node3D();
        AddChild(_spin);
        _spin.AddChild(new MeshInstance3D
        {
            Mesh = AssetLibrary.GetMesh("weapon_sword"),
            Scale = Vector3.One * 1.8f,
            RotationDegrees = new Vector3(180, 0, 0),
            Position = new Vector3(0, 2.1f, 0),
        });
        AddChild(RoomFactory.Light(new Vector3(0, 1.5f, 0), new Color("ffe9a0"), 16, 4));
        AddChild(new Label3D
        {
            Text = "Espada do Discernimento",
            Position = new Vector3(0, 3, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 96,
            PixelSize = 0.005f,
        });
        AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 6, 0),
            Mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.7f, Height = 12, CapTop = false, CapBottom = false },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(1, 0.92f, 0.55f, 0.14f),
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        });
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        _spin.Rotation = new Vector3(0, _age * 1.4f, 0);
        _spin.Position = new Vector3(0, Mathf.Sin(_age * 2) * 0.15f, 0);
        var offset = (Player.GlobalPosition - GlobalPosition) with { Y = 0 };
        if (_taken || _age < 1 || offset.Length() > 1.8f) return;
        _taken = true;
        Collected?.Invoke();
    }
}
