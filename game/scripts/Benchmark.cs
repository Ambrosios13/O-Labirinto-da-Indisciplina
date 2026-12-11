using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Labirinto.Maze;

namespace Labirinto;

/// <summary>
/// Mede o desempenho em vistas fixas (mesma seed, mesmos enquadramentos) para comparar antes e depois.
/// Uso: godot --path game --resolution 1920x1080 -- --benchmark --seed 1. Resultado também em user://benchmark.txt.
/// </summary>
public partial class Benchmark : Node
{
    private const double Warmup = 1.5, Sample = 3;
    public WorldManager World { get; set; } = null!;

    private readonly List<double> _frames = new();
    private ulong _last;
    private double _gpu, _cpu;
    private int _gpuSamples;
    private bool _sampling;

    public override async void _Ready()
    {
        World.Player.ControlsEnabled = false;
        World.Enemies.Enabled = false;
        World.Hud.SetMessage("");
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        await Wait(4); // compilação de shaders

        var report = new StringBuilder();
        var layout = World.Layout;
        report.AppendLine($"Benchmark seed {layout.Seed}, {DisplayServer.WindowGetSize()}, {RenderingServer.GetVideoAdapterName()}");
        var results = new List<(double Avg, double P95, double Gpu)>();
        foreach (var (name, position, yaw) in Views(layout))
        {
            World.Player.Teleport(position, yaw);
            World.Player.Look(yaw, -0.12f);
            var line = await Measure(name);
            results.Add(line.Numbers);
            report.AppendLine(line.Text);
            GD.Print(line.Text);
        }

        // Horda: muitos personagens ao mesmo tempo, o pior caso do combate.
        var arena = layout.Rooms.First(r => r.Kind == RoomKind.Arena);
        var spot = MazeBuilder.CellToWorld(layout, arena.CenterX, arena.CenterY) + new Vector3(-12, 0.1f, 20);
        World.Player.Teleport(spot, 0);
        for (int i = 0; i < 16; i++)
            World.Enemies.Spawn(spot + new Vector3(-6 + (i % 8) * 1.7f, 0, -6 - i / 8 * 3f), -100 - i, i % 4 == 0 ? EnemyKind.Rastejante : EnemyKind.Skeleton);
        var horde = await Measure("horda");
        results.Add(horde.Numbers);
        report.AppendLine(horde.Text);
        GD.Print(horde.Text);

        string total = $"BENCH total: média {results.Average(r => r.Avg):F2} ms, pior p95 {results.Max(r => r.P95):F2} ms, GPU média {results.Average(r => r.Gpu):F2} ms";
        report.AppendLine(total);
        GD.Print(total);
        using (var file = FileAccess.Open("user://benchmark.txt", FileAccess.ModeFlags.Write)) file.StoreString(report.ToString());
        GetTree().Quit();
    }

    /// <summary>Vistas escolhidas pela seed: os corredores retos mais longos (pior caso) e as salas.</summary>
    private static IEnumerable<(string, Vector3, float)> Views(MazeLayout layout)
    {
        yield return ("gruta", Cave.SpawnPoint, 0);
        var straights = new List<(int Run, int X, int Y, bool NorthSouth)>();
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                if (layout.RoomAt(x, y) >= 0) continue;
                int mask = layout.MaskAt(x, y);
                bool ns = mask == (Dir.N | Dir.S), ew = mask == (Dir.E | Dir.W);
                if (!ns && !ew) continue;
                int run = 0;
                for (int k = 1; ; k++)
                {
                    int nx = ns ? x : x + k, ny = ns ? y - k : y;
                    if (!layout.InBounds(nx, ny) || layout.RoomAt(nx, ny) >= 0 || (layout.MaskAt(nx, ny) & (ns ? Dir.S : Dir.W)) == 0) break;
                    run++;
                }
                straights.Add((run, x, y, ns));
            }
        int index = 0;
        foreach (var s in straights.OrderByDescending(s => s.Run).ThenBy(s => s.Y * layout.Width + s.X).Take(4))
            yield return ($"corredor{++index} ({s.Run} células)", MazeBuilder.CellToWorld(layout, s.X, s.Y) + new Vector3(0, 0.1f, 0), s.NorthSouth ? 0 : -Mathf.Pi / 2);
        var arena = layout.Rooms.First(r => r.Kind == RoomKind.Arena);
        yield return ("arena", MazeBuilder.CellToWorld(layout, arena.CenterX, arena.CenterY) + new Vector3(0, 0.1f, 29), 0);
    }

    private async Task<(string Text, (double, double, double) Numbers)> Measure(string name)
    {
        await Wait(Warmup);
        _frames.Clear();
        _gpu = _cpu = 0;
        _gpuSamples = 0;
        _last = Time.GetTicksUsec();
        _sampling = true;
        await Wait(Sample);
        _sampling = false;
        var sorted = _frames.OrderBy(f => f).ToList();
        double avg = sorted.Average(), p95 = sorted[(int)(sorted.Count * 0.95)], gpu = _gpu / _gpuSamples, cpu = _cpu / _gpuSamples;
        string text = $"BENCH {name}: média {avg:F2} ms ({1000 / avg:F0} FPS), p95 {p95:F2} ms, GPU {gpu:F2} ms, CPU render {cpu:F2} ms, " +
                      $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} draw calls, " +
                      $"{Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} primitivas, " +
                      $"{Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame)} objetos";
        return (text, (avg, p95, gpu));
    }

    public override void _Process(double delta)
    {
        if (!_sampling) return;
        ulong now = Time.GetTicksUsec();
        _frames.Add((now - _last) / 1000.0);
        _last = now;
        var viewport = GetViewport().GetViewportRid();
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
        _cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport);
        _gpuSamples++;
    }

    private SignalAwaiter Wait(double seconds) => ToSignal(GetTree().CreateTimer(seconds, true, false, true), SceneTreeTimer.SignalName.Timeout);
}
