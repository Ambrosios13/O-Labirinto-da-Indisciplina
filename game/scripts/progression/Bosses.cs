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
        new("O Adiador", "a Procrastinação", true),
        new("As Máscaras", "a Distração", true),
        new("O Devorador", "a Gula", true),
        new("O Dorminhoco", "a Preguiça", true),
        new("O Espelho", "a Vaidade", true),
        new("O Colecionador", "a Ganância", true),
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

    // O Adiador: deixa tudo para depois. Marca o chão e as marcas explodem mais tarde.
    public static readonly BossAttack Clock = new("relógio", 0.7f, 0.3f, 0.8f, 26, true, 2.6f, 360);
    public static readonly BossAttack Hand = new("ponteiro", 0.6f, 0.2f, 0.8f, 22, false, 4f, 160);
    public static readonly BossAttack Sand = new("ampulheta", 0.9f, 0.4f, 1f, 24, true, 2.2f, 360);
    public static readonly IReadOnlyList<BossAttack> Adiador = new[] { Clock, Hand, Sand };

    // As Máscaras: distrai. Cópias falsas e máscaras atiradas de todo lado.
    public static readonly BossAttack Masks = new("máscaras", 0.6f, 0.3f, 0.7f, 20, false, 1f, 60);
    public static readonly BossAttack Swap = new("troca", 0.7f, 0.3f, 0.6f, 20, false, 1f, 360);
    public static readonly BossAttack Lunge = new("estocada", 0.55f, 0.35f, 0.8f, 24, false, 2f, 360);
    public static readonly IReadOnlyList<BossAttack> Mascaras = new[] { Masks, Swap, Lunge };

    // O Devorador: puxa tudo para a boca.
    public static readonly BossAttack Inhale = new("inalar", 0.8f, 2.2f, 1.1f, 38, true, 14f, 80);
    public static readonly BossAttack Spit = new("cuspe", 0.7f, 0.3f, 0.9f, 20, true, 2.4f, 360);
    public static readonly BossAttack Belly = new("barrigada", 0.9f, 0.15f, 1.1f, 30, true, 4.2f, 360);
    public static readonly IReadOnlyList<BossAttack> Devorador = new[] { Inhale, Spit, Belly };

    // O Dorminhoco: o ronco vira onda de choque; o bocejo deixa tudo lento.
    public static readonly BossAttack Snore = new("ronco", 0.9f, 1.8f, 1.2f, 26, true, 30f, 360);
    public static readonly BossAttack Yawn = new("bocejo", 0.8f, 0.4f, 1f, 20, true, 4.5f, 360);
    public static readonly BossAttack RollOver = new("rolada", 0.85f, 1.4f, 1.3f, 34, true, 2.6f, 360);
    public static readonly IReadOnlyList<BossAttack> Dorminhoco = new[] { Snore, Yawn, RollOver };

    // O Espelho: devolve os golpes e corta a arena com luz.
    public static readonly BossAttack Reflect = new("reflexo", 0.5f, 3f, 0.6f, 20, false, 1f, 360);
    public static readonly BossAttack Beam = new("feixe", 0.9f, 1.2f, 1f, 30, true, 24f, 70);
    public static readonly BossAttack Shards = new("estilhaços", 0.6f, 0.2f, 0.8f, 22, false, 1f, 360);
    public static readonly BossAttack MirrorCut = new("corte", 0.5f, 0.2f, 0.7f, 24, false, 3.8f, 120);
    public static readonly IReadOnlyList<BossAttack> Espelho = new[] { Reflect, Beam, Shards, MirrorCut };

    // O Colecionador: chove moedas, chama cobradores e rouba curativos.
    public static readonly BossAttack CoinRain = new("chuva de moedas", 0.8f, 0.3f, 0.9f, 22, true, 1.8f, 360);
    public static readonly BossAttack Grab = new("garra", 0.6f, 0.2f, 0.8f, 26, false, 3.4f, 90);
    public static readonly BossAttack Collect = new("cobrança", 0.9f, 0.3f, 1f, 20, false, 1f, 360);
    public static readonly BossAttack Sack = new("saco", 1.0f, 0.2f, 1.2f, 32, true, 4.8f, 360);
    public static readonly IReadOnlyList<BossAttack> Colecionador = new[] { CoinRain, Grab, Collect, Sack };

    public static readonly IReadOnlyList<IReadOnlyList<BossAttack>> AllAttacks = new[] { Warden, Adiador, Mascaras, Devorador, Dorminhoco, Espelho, Colecionador };

    /// <summary>Fator do tempo de aviso na segunda fase.</summary>
    public const float EnragedWindup = 0.82f;
}
