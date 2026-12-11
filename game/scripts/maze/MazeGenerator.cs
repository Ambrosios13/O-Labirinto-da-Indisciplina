using System;
using System.Collections.Generic;
using System.Linq;

namespace Labirinto.Maze;

/// <summary>PRNG próprio (SplitMix64): a mesma seed dá o mesmo mapa em qualquer versão do .NET.</summary>
public sealed class DeterministicRandom
{
    private ulong _state;
    public DeterministicRandom(ulong seed) => _state = seed;

    public ulong NextULong()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public int Next(int exclusiveMax) => (int)(NextULong() % (ulong)exclusiveMax);
    public bool Chance(double probability) => (NextULong() >> 11) * (1.0 / (1UL << 53)) < probability;
}

public static class MazeGenerator
{
    public static MazeLayout Generate(MazeConfig config, ulong seed, IEnumerable<int> activeBosses)
    {
        var bosses = activeBosses.Distinct().OrderBy(id => id).ToArray();
        var problems = new List<string>();
        for (int attempt = 0; attempt < config.MaxAttempts; attempt++)
        {
            var random = new DeterministicRandom(seed + (ulong)attempt * 0xA0761D6478BD642FUL);
            var layout = new MazeLayout(config, seed);
            if (!PlaceRooms(layout, random, bosses))
            {
                problems.Add($"tentativa {attempt}: não coube(m) {bosses.Length} arena(s)");
                continue;
            }
            CarveCorridors(layout, random);
            AddLoops(layout, random);
            ConnectRooms(layout);

            var report = MazeValidator.Validate(layout);
            if (report.IsValid) return layout;
            problems.Add($"tentativa {attempt}: {string.Join("; ", report.Errors)}");
        }
        throw new InvalidOperationException($"Seed {seed}: nenhum labirinto válido.\n{string.Join('\n', problems)}");
    }

    private static bool PlaceRooms(MazeLayout layout, DeterministicRandom random, int[] bosses)
    {
        var config = layout.Config;
        int hubX = config.Width / 2 - config.HubSize / 2, hubY = config.Height / 2 - config.HubSize / 2;
        layout.Rooms.Add(new Room(RoomKind.Hub, -1, hubX, hubY, config.HubSize));

        int spanX = config.Width - 2 * config.ArenaMargin - config.ArenaSize + 1;
        int spanY = config.Height - 2 * config.ArenaMargin - config.ArenaSize + 1;
        if (bosses.Length > 0 && (spanX <= 0 || spanY <= 0)) return false;

        foreach (int boss in bosses)
        {
            bool placed = false;
            for (int i = 0; i < 500 && !placed; i++)
            {
                var room = new Room(RoomKind.Arena, boss,
                    config.ArenaMargin + random.Next(spanX), config.ArenaMargin + random.Next(spanY), config.ArenaSize);
                int distance = Math.Max(Math.Abs(room.CenterX - config.Width / 2), Math.Abs(room.CenterY - config.Height / 2));
                if (distance < config.ArenaMinHubDistance || layout.Rooms.Any(other => TooClose(room, other))) continue;
                layout.Rooms.Add(room);
                placed = true;
            }
            if (!placed) return false;
        }

        foreach (var room in layout.Rooms)
            for (int y = room.Y; y < room.Y + room.Size; y++)
                for (int x = room.X; x < room.X + room.Size; x++)
                {
                    if (x + 1 < room.X + room.Size) layout.Open(x, y, Dir.E);
                    if (y + 1 < room.Y + room.Size) layout.Open(x, y, Dir.S);
                }
        return true;
    }

    // Duas salas precisam de pelo menos 2 células de corredor entre si.
    private static bool TooClose(Room a, Room b) =>
        a.X < b.X + b.Size + 2 && b.X < a.X + a.Size + 2 && a.Y < b.Y + b.Size + 2 && b.Y < a.Y + a.Size + 2;

    /// <summary>DFS aleatorizado só nas células de corredor: as arenas nunca viram ponte.</summary>
    private static void CarveCorridors(MazeLayout layout, DeterministicRandom random)
    {
        var visited = new bool[layout.Openings.Length];
        var hub = layout.Rooms[0];
        var stack = new Stack<(int X, int Y, int Heading)>();
        var start = (X: hub.CenterX, Y: hub.Y - 1, Heading: Dir.N);
        visited[layout.Index(start.X, start.Y)] = true;
        stack.Push(start);

        var options = new List<int>(4);
        while (stack.Count > 0)
        {
            var (x, y, heading) = stack.Peek();
            options.Clear();
            foreach (int side in Dir.All)
            {
                var (dx, dy) = Dir.Step(side);
                if (IsCorridor(layout, x + dx, y + dy) && !visited[layout.Index(x + dx, y + dy)]) options.Add(side);
            }
            if (options.Count == 0) { stack.Pop(); continue; }

            int chosen = options.Contains(heading) && random.Chance(layout.Config.Straightness)
                ? heading
                : options[random.Next(options.Count)];
            var step = Dir.Step(chosen);
            layout.Open(x, y, chosen);
            visited[layout.Index(x + step.X, y + step.Y)] = true;
            stack.Push((x + step.X, y + step.Y, chosen));
        }
    }

    private static void AddLoops(MazeLayout layout, DeterministicRandom random)
    {
        var options = new List<int>(4);
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                if (!IsCorridor(layout, x, y)) continue;
                int mask = layout.MaskAt(x, y);
                bool deadEnd = System.Numerics.BitOperations.PopCount((uint)mask) == 1;
                if (deadEnd && random.Chance(layout.Config.DeadEndBraid))
                {
                    options.Clear();
                    foreach (int side in Dir.All)
                    {
                        var (dx, dy) = Dir.Step(side);
                        if ((mask & side) == 0 && IsCorridor(layout, x + dx, y + dy)) options.Add(side);
                    }
                    if (options.Count > 0) layout.Open(x, y, options[random.Next(options.Count)]);
                }
                foreach (int side in new[] { Dir.E, Dir.S })
                {
                    var (dx, dy) = Dir.Step(side);
                    if (IsCorridor(layout, x + dx, y + dy) && random.Chance(layout.Config.ExtraConnectionChance))
                        layout.Open(x, y, side);
                }
            }
    }

    private static void ConnectRooms(MazeLayout layout)
    {
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            var room = layout.Rooms[i];
            var portals = new[]
            {
                (X: room.CenterX, Y: room.Y, Side: Dir.N),
                (X: room.X + room.Size - 1, Y: room.CenterY, Side: Dir.E),
                (X: room.CenterX, Y: room.Y + room.Size - 1, Side: Dir.S),
                (X: room.X, Y: room.CenterY, Side: Dir.W),
            };
            foreach (var (x, y, side) in portals)
            {
                layout.Open(x, y, side);
                layout.Portals.Add(new Portal(i, x, y, side));
            }
        }
    }

    private static bool IsCorridor(MazeLayout layout, int x, int y) => layout.InBounds(x, y) && layout.RoomAt(x, y) < 0;
}
