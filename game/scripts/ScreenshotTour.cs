using System.Linq;
using System.Threading.Tasks;
using Godot;
using Labirinto.Maze;

namespace Labirinto;

/// <summary>Fotografa pontos do mundo para revisar o visual sem jogar. Salva em user://shots.</summary>
public partial class ScreenshotTour : Node
{
    public WorldManager World { get; set; } = null!;

    public override async void _Ready()
    {
        World.Player.ControlsEnabled = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        DirAccess.MakeDirRecursiveAbsolute("user://shots");
        World.Hud.SetMessage("");
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        await ToSignal(GetTree().CreateTimer(4), SceneTreeTimer.SignalName.Timeout); // compilação de shaders

        await Shot("gruta", new Vector3(5, 0.1f, 12), 0.38f, 0.1f);

        var layout = World.Layout;
        var hub = layout.Rooms[0];
        await Shot("corredor", MazeBuilder.CellToWorld(layout, hub.CenterX, hub.Y - 1) + new Vector3(0, 0.1f, 4), 0, 0);

        var arena = layout.Rooms.First(r => r.Kind == RoomKind.Arena);
        await Shot("arena", MazeBuilder.CellToWorld(layout, arena.CenterX, arena.CenterY) + new Vector3(0, 0.1f, 29), 0, 0.05f);

        World.Enemies.Enabled = false;
        if (World.Boss is { } warden)
        {
            var front = warden.Home + new Vector3(0, 0, 8);
            await Shot("boss", front, 0, 0.12f);
            World.Player.Restore();
            await Shot("boss_golpe", front, 0, -0.05f);
            // Instante em que a marca de aviso está no chão.
            var mark = warden.GetChildren().OfType<Telegraph>().First();
            World.Player.Restore();
            World.Player.Teleport(front + new Vector3(0, 0, 2), 0);
            World.Player.Look(0, -0.28f);
            for (int frame = 0; frame < 900 && !mark.Visible; frame++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree().CreateTimer(0.55), SceneTreeTimer.SignalName.Timeout);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng("user://shots/boss_aviso.png");
            World.Player.Restore();
            World.Player.Teleport(Cave.SpawnPoint, 0);
        }
        World.Player.Combat.HasSword = true;
        await Shot("espada", Cave.SpawnPoint, 0, 0);
        World.Player.Combat.HasSword = false;
        var duel = MazeBuilder.CellToWorld(layout, arena.CenterX, arena.CenterY) + new Vector3(8, 0.1f, 20);
        World.Player.Teleport(duel, 0);
        var enemy = World.Enemies.Spawn(duel + new Vector3(-0.3f, 0, -2.6f), -1);
        enemy.Rotation = new Vector3(0, Mathf.Pi, 0);
        await Shot("inimigo", duel, 0, -0.1f);

        // Um ponto do corredor com adereço grande, para conferir os marcos.
        await Shot("regiao", MazeBuilder.CellToWorld(layout, arena.CenterX, arena.Y - 1) + new Vector3(4, 0.1f, 0), Mathf.Pi / 2, 0);
        foreach (var prop in new[] { "prop_idol", "prop_mushrooms" })
            if (FindProp(prop) is { } at)
                await Shot(prop, at.Origin + at.Basis.Z * 3.8f + new Vector3(0, 0.1f, 0), Mathf.Atan2(at.Basis.Z.X, at.Basis.Z.Z), 0.05f);

        World.Player.Combat.SetBlocking(true);
        await Shot("bloqueio", Cave.SpawnPoint, 0, 0);
        GD.Print("Imagens em " + ProjectSettings.GlobalizePath("user://shots"));
        GetTree().Quit();
    }

    private Transform3D? FindProp(string name)
    {
        var mesh = AssetLibrary.GetMesh(name);
        foreach (var node in World.Maze.FindChildren("*", nameof(MultiMeshInstance3D), true, false))
        {
            var instance = (MultiMeshInstance3D)node;
            if (instance.Multimesh.Mesh == mesh) return instance.GlobalTransform * instance.Multimesh.GetInstanceTransform(0);
        }
        return null;
    }

    private async Task Shot(string name, Vector3 position, float yaw, float pitch)
    {
        World.Player.Teleport(position, yaw);
        World.Player.Look(yaw, pitch);
        await ToSignal(GetTree().CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"user://shots/{name}.png");
        GD.Print($"{name}: {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} draw calls, " +
                 $"{Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} primitivas, {Engine.GetFramesPerSecond()} FPS");
    }
}
