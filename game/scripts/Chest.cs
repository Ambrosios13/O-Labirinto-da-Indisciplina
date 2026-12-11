using System;
using Godot;

namespace Labirinto;

/// <summary>Baú nos becos (e na arena, depois do boss). Abre com E e entrega os itens.</summary>
public partial class Chest : Node3D
{
    public const float Reach = 2.6f;
    public Item[] Loot { get; init; } = Array.Empty<Item>();
    public bool Opened { get; private set; }
    public event Action<Chest>? Looted;
    private Node3D _lid = null!;
    private OmniLight3D _glow = null!;

    public override void _Ready()
    {
        AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh("chest") });
        var body = new StaticBody3D { CollisionLayer = Player.WorldLayer, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.2f, 0.9f, 0.8f) }, Position = new Vector3(0, 0.45f, 0) });
        AddChild(body);
        _lid = new Node3D { Position = new Vector3(0, 0.62f, 0.33f) };
        AddChild(_lid);
        _lid.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh("chest_lid") });
        // Brilho fraco pela fresta: dá para achar no escuro.
        AddChild(_glow = new OmniLight3D { Position = new Vector3(0, 0.9f, -0.3f), LightColor = new Color("ffc060"), OmniRange = 3.5f, LightEnergy = 0.7f });
    }

    public void Open()
    {
        if (Opened) return;
        Opened = true;
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(_lid, "rotation:x", 1.9f, 0.45).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_glow, "light_energy", 2.5f, 0.2);
        tween.Chain().TweenProperty(_glow, "light_energy", 0f, 1.2);
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up * 0.9f, new Color("ffd070"), 30, 4);
        Sfx.Play(this, "pickup", null, -2);
        Looted?.Invoke(this);
    }
}
