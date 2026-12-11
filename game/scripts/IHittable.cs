using Godot;

namespace Labirinto;

/// <summary>Tudo o que a arma do jogador pode acertar.</summary>
public interface IHittable
{
    bool Dead { get; }
    /// <summary>Raio do corpo, somado ao alcance da arma.</summary>
    float BodyRadius { get; }
    Vector3 GlobalPosition { get; }
    /// <summary>Desequilibrado por um parry: o próximo golpe do jogador é crítico.</summary>
    bool Exposed { get; }
    void TakeHit(float damage, Vector3 knockback, bool heavy);
}
