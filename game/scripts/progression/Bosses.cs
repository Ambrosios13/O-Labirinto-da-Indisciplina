using System.Collections.Generic;

namespace Labirinto;

public sealed record BossInfo(string Name, string Title, bool Implemented);

/// <summary>Um ataque de boss. Reach é o alcance (ou raio); ArcDegrees, a abertura à frente.</summary>
public sealed record BossAttack(string Name, float Windup, float Active, float Recover, float Damage, bool Unblockable, float Reach, float ArcDegrees);

public static class Bosses
{
    public static readonly BossInfo[] All =
    {
        new("O Carcereiro", "a Raiva", true),
        new("O Adiador", "a Procrastinação", false),
        new("As Máscaras", "a Distração", false),
        new("O Devorador", "a Gula", false),
        new("O Dorminhoco", "a Preguiça", false),
        new("O Espelho", "a Vaidade", false),
        new("O Colecionador", "a Ganância", false),
    };

    // Orçamento comum de dificuldade: todo boss deve ficar nestas faixas (há teste para isso).
    public const float SwordDamage = 1.6f, SwordRange = 0.5f;
    public const float FirstHealth = 650;
    /// <summary>Mais vida porque são enfrentados com a espada: o número de golpes fica igual.</summary>
    public const float FinalHealth = FirstHealth * SwordDamage;
    public const float MinWindup = 0.45f, MinDamage = 20, MaxDamage = 40;

    public static readonly BossAttack Bash = new("empurrão", 0.55f, 0.2f, 0.7f, 22, false, 3.4f, 100);
    public static readonly BossAttack Sweep = new("varredura", 0.9f, 0.22f, 1.0f, 28, true, 6.2f, 220);
    public static readonly BossAttack Slam = new("esmagamento", 1.05f, 0.12f, 1.2f, 38, true, 4.2f, 360);
    public static readonly BossAttack Charge = new("investida", 0.8f, 1.3f, 0.9f, 32, true, 2.1f, 360);

    public static readonly IReadOnlyList<BossAttack> Warden = new[] { Bash, Sweep, Slam, Charge };

    /// <summary>Fator do tempo de aviso na segunda fase.</summary>
    public const float EnragedWindup = 0.82f;
}
