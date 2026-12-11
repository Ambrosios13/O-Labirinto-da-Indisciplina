using Godot;

namespace Labirinto;

/// <summary>Faz uma luz oscilar de leve, como chama.</summary>
public partial class Flicker : Node
{
    public float Amount { get; set; } = 0.14f;
    private OmniLight3D _light = null!;
    private float _energy, _time;
    /// <summary>Multiplicador de entrada e saída (0 a 1), separado da oscilação.</summary>
    public float Fade { get; set; } = 1;

    public static void Add(OmniLight3D light, float amount = 0.14f) => light.AddChild(new Flicker { Amount = amount });

    public override void _Ready()
    {
        _light = GetParent<OmniLight3D>();
        _energy = _light.LightEnergy;
        _time = GD.Randf() * 100; // cada chama no seu ritmo
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        float wave = Mathf.Sin(_time * 7.3f) * 0.5f + Mathf.Sin(_time * 13.1f) * 0.3f + Mathf.Sin(_time * 2.2f) * 0.2f;
        _light.LightEnergy = _energy * Fade * (1 + wave * Amount);
    }
}
