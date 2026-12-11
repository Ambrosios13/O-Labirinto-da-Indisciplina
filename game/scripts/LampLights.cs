using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Labirinto;

/// <summary>
/// Há centenas de luminárias no mapa, mas só um punhado de luzes reais,
/// que se movem para as luminárias mais próximas do jogador.
/// </summary>
public partial class LampLights : Node3D
{
    private const int Count = 12;
    private readonly List<OmniLight3D> _lights = new();
    private List<Vector3> _anchors = new();
    private double _cooldown;

    public Node3D? Target { get; set; }

    public override void _Ready()
    {
        for (int i = 0; i < Count; i++)
        {
            var light = RoomFactory.Light(Vector3.Zero, new Color("55e0a0"), 11, 1.3f);
            light.Visible = false;
            Flicker.Add(light, 0.07f);
            _lights.Add(light);
            AddChild(light);
        }
    }

    public void SetAnchors(List<Vector3> anchors)
    {
        _anchors = anchors;
        _cooldown = 0;
    }

    public override void _Process(double delta)
    {
        if (Target == null || (_cooldown -= delta) > 0) return;
        _cooldown = 0.3;
        var from = Target.GlobalPosition;
        var nearest = _anchors.OrderBy(a => a.DistanceSquaredTo(from)).Take(Count).ToList();
        for (int i = 0; i < Count; i++)
        {
            _lights[i].Visible = i < nearest.Count;
            if (i < nearest.Count) _lights[i].Position = nearest[i];
        }
    }
}
