using System.Collections.Generic;
using System.Linq;
using Labirinto.Maze;

namespace Labirinto;

/// <summary>
/// Estado da partida, só em memória. Regra: derrotar os 4 primeiros bosses (em qualquer ordem);
/// o 4º deixa a Espada do Discernimento; com ela, derrotar os TRÊS finais vence o jogo.
/// </summary>
public sealed class GameState
{
    public const int FirstBosses = 4, FinalBosses = 3;
    private readonly HashSet<int> _defeated = new();

    public ulong RunSeed { get; init; }
    public int Generation { get; private set; }
    public bool HasSword { get; private set; }
    public bool Victory { get; private set; }
    public Inventory Items { get; } = new();

    public int FirstDefeated => _defeated.Count(id => id < FirstBosses);
    public int FinalDefeated => _defeated.Count(id => id >= FirstBosses);
    /// <summary>Os quatro caíram e a espada está no chão esperando.</summary>
    public bool SwordPending => !HasSword && FirstDefeated == FirstBosses;

    public IEnumerable<int> ActiveBosses
    {
        get
        {
            if (Victory) return Enumerable.Empty<int>();
            var range = HasSword ? Enumerable.Range(FirstBosses, FinalBosses) : Enumerable.Range(0, FirstBosses);
            return range.Where(id => !_defeated.Contains(id));
        }
    }

    public bool Defeat(int bossId)
    {
        if (!ActiveBosses.Contains(bossId)) return false;
        _defeated.Add(bossId);
        if (FinalDefeated == FinalBosses) Victory = true;
        return true;
    }

    public void TakeSword()
    {
        if (SwordPending) HasSword = true;
    }

    /// <summary>A primeira geração usa a própria seed da partida; as seguintes derivam dela.</summary>
    public ulong NextSeed()
    {
        ulong seed = Generation == 0 ? RunSeed : new DeterministicRandom(RunSeed + (ulong)Generation).NextULong();
        Generation++;
        return seed;
    }
}
