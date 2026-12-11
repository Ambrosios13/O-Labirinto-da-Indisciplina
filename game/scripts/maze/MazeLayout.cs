using System;
using System.Collections.Generic;

namespace Labirinto.Maze;

/// <summary>Lados de uma célula. Norte = -Z no mundo 3D.</summary>
public static class Dir
{
    public const int N = 1, E = 2, S = 4, W = 8;
    public static readonly int[] All = { N, E, S, W };

    public static int Opposite(int d) => ((d << 2) | (d >> 2)) & 15;
    public static int Rotate(int mask, int quarters) => ((mask << quarters) | (mask >> (4 - quarters))) & 15;
    public static (int X, int Y) Step(int d) => d switch
    {
        N => (0, -1),
        E => (1, 0),
        S => (0, 1),
        W => (-1, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(d)),
    };
}

public sealed record MazeConfig
{
    public int Width { get; init; } = 73;
    public int Height { get; init; } = 73;
    public float CellSize { get; init; } = 10f;
    public int HubSize { get; init; } = 3;
    public int ArenaSize { get; init; } = 7;
    /// <summary>Células livres entre uma arena e a borda do mapa.</summary>
    public int ArenaMargin { get; init; } = 2;
    /// <summary>Distância mínima (em células) do centro da arena ao centro do mapa.</summary>
    public int ArenaMinHubDistance { get; init; } = 14;
    /// <summary>Fração dos becos sem saída que viram circuito.</summary>
    public double DeadEndBraid { get; init; } = 0.65;
    /// <summary>Chance de abrir uma parede qualquer, criando rotas alternativas.</summary>
    public double ExtraConnectionChance { get; init; } = 0.02;
    /// <summary>Preferência do escavador por seguir reto (corredores mais longos).</summary>
    public double Straightness { get; init; } = 0.3;
    public int MaxAttempts { get; init; } = 20;
}

public enum RoomKind { Hub, Arena }

public sealed record Room(RoomKind Kind, int BossId, int X, int Y, int Size)
{
    public int CenterX => X + Size / 2;
    public int CenterY => Y + Size / 2;
    public bool Contains(int x, int y) => x >= X && x < X + Size && y >= Y && y < Y + Size;
}

/// <summary>Abertura de uma sala: célula interna (X, Y) e o lado que dá para o corredor.</summary>
public sealed record Portal(int RoomIndex, int X, int Y, int Side);

public sealed class MazeLayout
{
    public MazeConfig Config { get; }
    public ulong Seed { get; }
    public byte[] Openings { get; }
    public List<Room> Rooms { get; } = new();
    public List<Portal> Portals { get; } = new();

    public MazeLayout(MazeConfig config, ulong seed)
    {
        Config = config;
        Seed = seed;
        Openings = new byte[config.Width * config.Height];
    }

    public int Width => Config.Width;
    public int Height => Config.Height;
    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public int Index(int x, int y) => y * Width + x;
    public int MaskAt(int x, int y) => Openings[Index(x, y)];

    public int RoomAt(int x, int y)
    {
        for (int i = 0; i < Rooms.Count; i++)
            if (Rooms[i].Contains(x, y)) return i;
        return -1;
    }

    /// <summary>Abre a passagem entre uma célula e sua vizinha, nos dois sentidos.</summary>
    public void Open(int x, int y, int side)
    {
        var (dx, dy) = Dir.Step(side);
        Openings[Index(x, y)] |= (byte)side;
        Openings[Index(x + dx, y + dy)] |= (byte)Dir.Opposite(side);
    }

    /// <summary>Busca em largura. Devolve o "pai" de cada célula alcançada (-1 = não alcançada).</summary>
    public int[] Explore(int start, Func<int, int, bool>? canEnter = null)
    {
        var parent = new int[Openings.Length];
        Array.Fill(parent, -1);
        parent[start] = start;
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            int x = current % Width, y = current / Width;
            foreach (int side in Dir.All)
            {
                if ((Openings[current] & side) == 0) continue;
                var (dx, dy) = Dir.Step(side);
                if (!InBounds(x + dx, y + dy)) continue;
                int next = Index(x + dx, y + dy);
                if (parent[next] != -1 || (canEnter != null && !canEnter(x + dx, y + dy))) continue;
                parent[next] = current;
                queue.Enqueue(next);
            }
        }
        return parent;
    }

    /// <summary>Caminho de células entre dois pontos, ou lista vazia.</summary>
    public List<(int X, int Y)> FindPath((int X, int Y) from, (int X, int Y) to)
    {
        var path = new List<(int, int)>();
        var parent = Explore(Index(from.X, from.Y));
        int current = Index(to.X, to.Y);
        if (parent[current] == -1) return path;
        while (true)
        {
            path.Add((current % Width, current / Width));
            if (parent[current] == current) break;
            current = parent[current];
        }
        path.Reverse();
        return path;
    }

    /// <summary>Impressão digital da topologia, para comparar gerações.</summary>
    public ulong Fingerprint()
    {
        ulong hash = 14695981039346656037UL;
        void Mix(int value) => hash = (hash ^ (uint)value) * 1099511628211UL;
        foreach (byte mask in Openings) Mix(mask);
        foreach (var room in Rooms) { Mix(room.BossId); Mix(room.X); Mix(room.Y); }
        return hash;
    }
}
