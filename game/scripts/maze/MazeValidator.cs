using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Labirinto.Maze;

public sealed class ValidationReport
{
    public List<string> Errors { get; } = new();
    public bool IsValid => Errors.Count == 0;
    public int CorridorCells { get; set; }
    public int DeadEnds { get; set; }
    /// <summary>Número de circuitos independentes da rede de corredores.</summary>
    public int Loops { get; set; }
}

public static class MazeValidator
{
    public static ValidationReport Validate(MazeLayout layout)
    {
        var report = new ValidationReport();
        CheckRooms(layout, report);
        if (!report.IsValid) return report;
        CheckOpenings(layout, report);
        CheckConnectivity(layout, report);
        return report;
    }

    private static void CheckRooms(MazeLayout layout, ValidationReport report)
    {
        var hubs = layout.Rooms.Where(r => r.Kind == RoomKind.Hub).ToList();
        if (hubs.Count != 1 || layout.Rooms[0].Kind != RoomKind.Hub)
        {
            report.Errors.Add("deve existir exatamente uma gruta, na posição 0");
            return;
        }
        var hub = hubs[0];
        if (hub.CenterX != layout.Width / 2 || hub.CenterY != layout.Height / 2)
            report.Errors.Add("a gruta não está no centro");

        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            var a = layout.Rooms[i];
            if (a.X < 0 || a.Y < 0 || a.X + a.Size > layout.Width || a.Y + a.Size > layout.Height)
                report.Errors.Add($"sala {i} fora dos limites");
            for (int j = i + 1; j < layout.Rooms.Count; j++)
            {
                var b = layout.Rooms[j];
                // "<=" também reprova salas encostadas.
                if (a.X <= b.X + b.Size && b.X <= a.X + a.Size && a.Y <= b.Y + b.Size && b.Y <= a.Y + a.Size)
                    report.Errors.Add($"salas {i} e {j} sobrepostas ou encostadas");
            }
        }
    }

    private static void CheckOpenings(MazeLayout layout, ValidationReport report)
    {
        var portals = layout.Portals.Select(p => (p.X, p.Y, p.Side)).ToHashSet();
        int asymmetric = 0, outside = 0, empty = 0, illegal = 0, walled = 0;
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                int mask = layout.MaskAt(x, y), room = layout.RoomAt(x, y);
                if (mask == 0) empty++;
                foreach (int side in Dir.All)
                {
                    var (dx, dy) = Dir.Step(side);
                    bool open = (mask & side) != 0;
                    if (!layout.InBounds(x + dx, y + dy))
                    {
                        if (open) outside++;
                        continue;
                    }
                    if (open != ((layout.MaskAt(x + dx, y + dy) & Dir.Opposite(side)) != 0)) asymmetric++;
                    int other = layout.RoomAt(x + dx, y + dy);
                    if (room < 0) continue;
                    if (other == room) { if (!open) walled++; }
                    else if (open != portals.Contains((x, y, side)) || (open && other >= 0)) illegal++;
                }
            }
        if (asymmetric > 0) report.Errors.Add($"{asymmetric} passagens abertas só de um lado");
        if (outside > 0) report.Errors.Add($"{outside} passagens para fora do mapa");
        if (empty > 0) report.Errors.Add($"{empty} células totalmente fechadas");
        if (walled > 0) report.Errors.Add($"{walled} paredes dentro de salas");
        if (illegal > 0) report.Errors.Add($"{illegal} aberturas de sala fora dos portais declarados, ou portais bloqueados");
    }

    private static void CheckConnectivity(MazeLayout layout, ValidationReport report)
    {
        var hub = layout.Rooms[0];
        int start = layout.Index(hub.CenterX, hub.CenterY);

        int unreachable = layout.Explore(start).Count(p => p == -1);
        if (unreachable > 0) report.Errors.Add($"{unreachable} células sem rota até a gruta");

        // Remove as arenas do grafo: todo o resto precisa continuar ligado.
        var arenaCell = new bool[layout.Openings.Length];
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                int room = layout.RoomAt(x, y);
                arenaCell[layout.Index(x, y)] = room > 0;
            }
        var withoutArenas = layout.Explore(start, (x, y) => !arenaCell[layout.Index(x, y)]);
        int bridged = 0;
        for (int i = 0; i < withoutArenas.Length; i++)
            if (!arenaCell[i] && withoutArenas[i] == -1) bridged++;
        if (bridged > 0) report.Errors.Add($"{bridged} células só alcançáveis atravessando uma arena");

        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            var sides = new HashSet<int>();
            foreach (var portal in layout.Portals.Where(p => p.RoomIndex == i))
            {
                var (dx, dy) = Dir.Step(portal.Side);
                int x = portal.X + dx, y = portal.Y + dy;
                if (layout.InBounds(x, y) && layout.RoomAt(x, y) < 0 && withoutArenas[layout.Index(x, y)] != -1)
                    sides.Add(portal.Side);
            }
            if (sides.Count < 2) report.Errors.Add($"sala {i} tem menos de 2 acessos válidos");
        }

        int nodes = 0, edges = 0;
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                if (layout.RoomAt(x, y) >= 0) continue;
                nodes++;
                int mask = layout.MaskAt(x, y);
                if (BitOperations.PopCount((uint)mask) == 1) report.DeadEnds++;
                if ((mask & Dir.E) != 0 && layout.InBounds(x + 1, y) && layout.RoomAt(x + 1, y) < 0) edges++;
                if ((mask & Dir.S) != 0 && layout.InBounds(x, y + 1) && layout.RoomAt(x, y + 1) < 0) edges++;
            }
        report.CorridorCells = nodes;
        report.Loops = Math.Max(0, edges - nodes + 1);
        if (report.Loops == 0) report.Errors.Add("labirinto sem circuitos");
    }
}
