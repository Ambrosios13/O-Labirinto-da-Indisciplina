using System;

namespace Labirinto;

public enum Item { Curativo, Elixir, Pedra }

/// <summary>Itens do jogador. Sobrevivem às mudanças do labirinto (só em memória, como o resto).</summary>
public sealed class Inventory
{
    public const float CurativoHeal = 45, ElixirSeconds = 30, PedraSeconds = 45;
    private readonly int[] _counts = new int[3];

    public static readonly string[] Names = { "Curativo", "Elixir de fôlego", "Pedra de amolar" };
    public static readonly string[] Keys = { "Q", "R", "F" };

    public Inventory() => _counts[(int)Item.Curativo] = 2;

    public int Count(Item item) => _counts[(int)item];
    public void Add(Item item, int amount = 1) => _counts[(int)item] += amount;

    public bool Take(Item item)
    {
        if (_counts[(int)item] <= 0) return false;
        _counts[(int)item]--;
        return true;
    }

    /// <summary>Conteúdo de um baú, decidido pela posição (mesma seed, mesmo baú). Curativos são os mais comuns.</summary>
    public static Item[] Loot(ulong hash, bool boss)
    {
        if (boss) return new[] { Item.Curativo, Item.Curativo, (hash & 1) == 0 ? Item.Elixir : Item.Pedra };
        int roll = (int)(hash % 100);
        return roll switch
        {
            < 45 => new[] { Item.Curativo },
            < 60 => new[] { Item.Curativo, Item.Curativo },
            < 80 => new[] { Item.Elixir },
            _ => new[] { Item.Pedra },
        };
    }

    public static string Describe(Item[] items)
    {
        var parts = new string[items.Length];
        for (int i = 0; i < items.Length; i++) parts[i] = Names[(int)items[i]];
        return string.Join(", ", parts);
    }
}
