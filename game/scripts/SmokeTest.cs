using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Labirinto.Maze;

namespace Labirinto;

/// <summary>
/// Teste de integração dentro do Godot: anda de verdade, com física, até cada arena,
/// derrota os bosses um a um e confere a regeneração. Encerra com código 0 ou 1.
/// </summary>
public partial class SmokeTest : Node
{
    public WorldManager World { get; set; } = null!;
    private readonly List<string> _failures = new();

    public override async void _Ready()
    {
        try { await Run(); }
        catch (Exception e) { _failures.Add(e.ToString()); }
        GD.Print(_failures.Count == 0 ? "SMOKE TEST: OK" : "SMOKE TEST: FALHOU");
        foreach (var failure in _failures) GD.PrintErr("  " + failure);
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private void Check(bool condition, string message)
    {
        if (!condition) _failures.Add(message);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Run()
    {
        await Frames(30);
        World.Enemies.Enabled = false;
        await CombatTest();
        var cave = World.Cave;
        var goblin = World.Companion;
        await Frames(5);
        Check(goblin.Speaking != null, "goblin: não falou ao acordar");
        Check(!goblin.IsInGroup(Enemy.Group) && goblin.FindChildren("*", nameof(CollisionObject3D), true, false).Count == 0,
            "goblin: não pode ser alvo nem ter colisão");
        // Com o jogador parado, ele não pode virar estátua.
        var spots = new List<Vector3>();
        for (int i = 0; i < 40; i++)
        {
            await Frames(45);
            spots.Add(goblin.GlobalPosition);
        }
        float spread = spots.Max(s => s.DistanceTo(spots[0]));
        Check(spread > 1.5f, $"goblin: ficou parado (andou {spread:F1} m)");
        GD.Print($"  goblin passeou até {spread:F1} m de onde estava");
        var fingerprints = new HashSet<ulong>();
        bool bossTested = false;
        var tested = new HashSet<int>();
        await ItemsTest();

        while (true)
        {
            var layout = World.Layout;
            string label = $"geração {World.State.Generation}";
            Check(World.Player.IsOnFloor(), $"{label}: jogador não está no chão da gruta");
            Check(World.Player.Position.DistanceTo(Cave.SpawnPoint) < 0.5f, $"{label}: jogador fora do ponto inicial");
            Check(IsInstanceValid(cave) && World.Cave == cave && cave.Position == Vector3.Zero, $"{label}: a gruta mudou");
            Check(fingerprints.Add(layout.Fingerprint()), $"{label}: topologia repetida");
            var mazes = World.GetChildren().Count(c => c.Name.ToString().StartsWith("GeneratedMaze"));
            Check(mazes == 1, $"{label}: {mazes} labirintos na cena");
            var arenaBosses = layout.Rooms.Where(r => r.Kind == RoomKind.Arena).Select(r => r.BossId).ToList();
            Check(arenaBosses.SequenceEqual(World.State.ActiveBosses), $"{label}: arenas não batem com bosses ativos");

            var arena = layout.Rooms.First(r => r.Kind == RoomKind.Arena);
            await WalkTo((arena.CenterX, arena.CenterY), label);
            Check(IsInstanceValid(goblin) && goblin.GlobalPosition.DistanceTo(World.Player.GlobalPosition) < 25,
                $"{label}: o goblin não acompanhou o jogador");
            foreach (var other in World.BossNodes.OfType<Boss>().Where(b => tested.Add(b.BossId)).ToList())
                await OtherBossTest(other);
            if (!bossTested)
            {
                bossTested = true;
                await BossTest();
                continue;
            }
            await World.DefeatBoss(arena.BossId);
            if (World.State.Victory) break;
            if (World.State.SwordPending) await TakeSword();
            await Frames(10);
        }
        Check(!World.Player.ControlsEnabled, "vitória: o jogo continuou aceitando controles");
        Check(!World.State.ActiveBosses.Any(), "vitória: ainda há bosses ativos");
        GD.Print("  vitória verificada");
    }

    private async Task TakeSword()
    {
        Check(World.Sword != null, "o 4º boss não deixou a espada");
        if (World.Sword == null) return;
        await Frames(80);
        World.Player.Teleport(World.Sword.Position, 0);
        for (int frame = 0; frame < 600 && (!World.State.HasSword || World.Transitioning); frame++) await Frames(1);
        Check(World.State.HasSword && World.Player.Combat.HasSword, "a espada não foi coletada");
        GD.Print("  espada coletada");
    }

    /// <summary>Cada boss novo acorda, fere um jogador parado, apanha e reinicia quando ele sai.</summary>
    private async Task OtherBossTest(Boss boss)
    {
        var player = World.Player;
        string name = Bosses.All[boss.BossId].Name;
        player.Restore();
        player.Teleport(boss.Home + new Vector3(0, 0, 8), 0);
        int frames = 0;
        for (; frames < 1800 && player.Health >= 100; frames++) await Frames(1);
        Check(boss.Awake, $"{name}: não acordou");
        Check(player.Health < 100, $"{name}: não feriu um jogador parado em 30 s");
        player.Restore();
        float before = boss.Health;
        for (int i = 0; i < 12 && boss.Health >= before; i++)
        {
            boss.TakeHit(10, Vector3.Zero, false);
            await Frames(20);
            player.Restore();
        }
        Check(boss.Health < before, $"{name}: não recebeu dano");
        player.Teleport(boss.Home + new Vector3(70, 0, 0), 0);
        await Frames(10);
        Check(!boss.Awake && boss.Health == boss.MaxHealth && !boss.Dead, $"{name}: não reiniciou");
        player.Restore();
        GD.Print($"  {name} verificado (feriu em {frames / 60f:F1} s)");
    }

    /// <summary>Baús, curativos e o mapa que se revela.</summary>
    private async Task ItemsTest()
    {
        var player = World.Player;
        var items = World.State.Items;
        Check(items.Count(Item.Curativo) == 2, "itens: o jogo não começa com 2 curativos");
        Check(World.Chests.Count > 10, $"itens: poucos baús no labirinto ({World.Chests.Count})");
        var chest = World.Chests[0];
        int total = items.Count(Item.Curativo) + items.Count(Item.Elixir) + items.Count(Item.Pedra);
        player.Teleport(chest.GlobalPosition + chest.Basis.Z * -1.4f, 0);
        await Frames(5);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.E, Pressed = true });
        await Frames(5);
        Check(chest.Opened, "itens: E não abriu o baú");
        Check(items.Count(Item.Curativo) + items.Count(Item.Elixir) + items.Count(Item.Pedra) > total, "itens: o baú não deu nada");
        player.Restore();
        player.ReceiveHit(50, player.GlobalPosition + Vector3.Forward, true);
        float hurt = player.Health;
        int bandages = items.Count(Item.Curativo);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Q, Pressed = true });
        await Frames(60);
        Check(player.Health > hurt + 30 && items.Count(Item.Curativo) == bandages - 1, "itens: o curativo não curou");
        player.Restore();
        player.Teleport(Cave.SpawnPoint, 0);
        await Frames(10);
        GD.Print($"  baús: {World.Chests.Count} · curativo curou {player.Health - hurt:F0}");
    }

    /// <summary>O Carcereiro acorda, fere, reinicia se o jogador foge, muda de fase e morre.</summary>
    private async Task BossTest()
    {
        var player = World.Player;
        var boss = World.Warden;
        Check(boss != null, "o Carcereiro não está na arena");
        if (boss == null) return;

        player.Restore();
        player.Teleport(boss.Home + new Vector3(0, 0, 9), 0);
        for (int frame = 0; frame < 900 && player.Health >= 100; frame++) await Frames(1);
        Check(boss.Awake, "boss: não acordou");
        Check(player.Health < 100, "boss: não conseguiu acertar um jogador parado");

        player.Restore();
        player.Combat.SetBlocking(true);
        Check(player.ReceiveHit(20, player.GlobalPosition + new Vector3(0, 0, -1), true) == Combat.HitOutcome.Hit,
            "boss: golpe imbloqueável foi bloqueado");
        player.Combat.SetBlocking(false);

        // Um golpe do jogador, de verdade, precisa alcançar um corpo grande.
        player.Restore();
        float before = boss.Health;
        for (int attempt = 0; attempt < 5 && boss.Health >= before; attempt++)
        {
            player.Teleport(boss.GlobalPosition + new Vector3(0, 0, 2.6f), 0);
            player.Combat.Reset();
            player.Combat.PressAttack();
            await Frames(2);
            player.Combat.ReleaseAttack();
            await Frames(20);
            player.Restore();
        }
        Check(boss.Health < before, "boss: a arma não o alcançou");

        player.Teleport(boss.Home + new Vector3(60, 0, 0), 0);
        await Frames(10);
        Check(!boss.Awake && boss.Health == Bosses.FirstHealth, "boss: não reiniciou quando o jogador saiu da arena");

        player.Restore();
        player.Teleport(boss.Home + new Vector3(0, 0, 20), 0);
        await Frames(10);
        while (!boss.Enraged) boss.TakeHit(60, Vector3.Zero, false);
        Check(!boss.Dead, "boss: morreu antes da segunda fase");
        for (int frame = 0; frame < 600; frame++) { await Frames(1); player.Restore(); }
        while (!boss.Dead) boss.TakeHit(60, Vector3.Zero, false);
        for (int frame = 0; frame < 900 && (World.State.FirstDefeated == 0 || World.Transitioning); frame++) await Frames(1);
        Check(World.State.FirstDefeated == 1, "boss: a morte não contou");
        GD.Print("  Carcereiro verificado");
    }

    /// <summary>Luta de verdade na gruta: acertar, matar, apanhar, bloquear, aparar, esquivar e morrer.</summary>
    private async Task CombatTest()
    {
        var player = World.Player;
        var spot = new Vector3(8, 0.1f, 8);
        player.Teleport(spot, 0);
        await Frames(5);

        var victim = World.Enemies.Spawn(spot + new Vector3(0, 0, -1.8f), -1);
        for (int swing = 0; swing < 12 && !victim.Dead; swing++)
        {
            victim.Position = spot + new Vector3(0, 0, -1.8f);
            player.Combat.PressAttack();
            await Frames(2);
            player.Combat.ReleaseAttack();
            await Frames(30);
        }
        Check(victim.Dead, $"combate: golpes não mataram o inimigo (vida {victim.Health})");
        float behind = player.Camera.GlobalPosition.DistanceTo(player.GlobalPosition + Vector3.Up * 1.6f);
        Check(behind > 1.5f, $"câmera: não está em terceira pessoa ({behind:F1} m)");

        player.Restore();
        var bones = World.Enemies.Spawn(spot + new Vector3(0, 0, -1.8f), -3, EnemyKind.Skeleton);
        for (int swing = 0; swing < 12 && !bones.Dead; swing++)
        {
            bones.Position = spot + new Vector3(0, 0, -1.8f);
            player.Combat.PressAttack();
            await Frames(2);
            player.Combat.ReleaseAttack();
            await Frames(30);
        }
        Check(bones.Dead, $"combate: golpes não mataram o esqueleto (vida {bones.Health})");

        player.Restore();
        var attacker = World.Enemies.Spawn(spot + new Vector3(0, 0, -2f), -2);
        for (int frame = 0; frame < 400 && player.Health >= 100; frame++) await Frames(1);
        Check(player.Health < 100, "combate: o inimigo não conseguiu ferir o jogador");

        // Bloqueio: dano reduzido. Aparar: nenhum dano. Esquiva: invulnerável.
        attacker.TakeHit(1000, Vector3.Zero, true);
        await Frames(5);
        var front = player.GlobalPosition + new Vector3(0, 0, -1.5f);
        player.Restore();
        player.Combat.SetBlocking(true);
        Check(player.ReceiveHit(20, front) == Combat.HitOutcome.Parried && player.Health == 100, "combate: aparar no tempo certo falhou");
        await Frames(30);
        Check(player.ReceiveHit(20, front) == Combat.HitOutcome.Blocked && player.Health > 90, "combate: bloqueio falhou");
        player.Combat.SetBlocking(false);
        await Frames(5);
        var before = player.GlobalPosition;
        Check(player.Dodge(Vector3.Back) && player.ReceiveHit(20, front) == Combat.HitOutcome.Dodged, "combate: rolamento não protegeu");
        await Frames(45);
        float rolled = player.GlobalPosition.DistanceTo(before);
        Check(!player.Rolling && rolled > 2.5f, $"combate: rolamento andou {rolled:F1} m");

        player.ReceiveHit(1000, front);
        Check(player.Dead, "combate: dano letal não matou");
        for (int frame = 0; frame < 300 && World.Transitioning; frame++) await Frames(1);
        Check(!player.Dead && player.Health == 100 && player.Position.DistanceTo(Cave.SpawnPoint) < 0.5f, "combate: não renasceu na gruta");
        GD.Print("  combate verificado");
    }

    /// <summary>Anda da gruta até uma célula (ou até entrar numa arena) seguindo o caminho de células.</summary>
    private async Task WalkTo((int X, int Y) goal, string label)
    {
        var layout = World.Layout;
        var hub = layout.Rooms[0];
        var path = layout.FindPath((hub.CenterX, hub.CenterY), goal);
        int exit = path.FindIndex(c => layout.RoomAt(c.X, c.Y) != 0);
        int entry = path.FindIndex(c => layout.RoomAt(c.X, c.Y) > 0);
        if (entry < 0) entry = path.Count - 1;
        var door = MazeBuilder.CellToWorld(layout, path[exit - 1].X, path[exit - 1].Y);

        // Dentro da gruta, contorna o monólito central.
        var waypoints = new List<Vector3>();
        if (door.Z < -1) waypoints.AddRange(new[] { new Vector3(8, 0, 6), new Vector3(8, 0, -8) });
        else if (door.X > 1) waypoints.Add(new Vector3(8, 0, 6));
        else if (door.X < -1) waypoints.Add(new Vector3(-8, 0, 6));
        waypoints.Add(door);
        waypoints.AddRange(path.GetRange(exit, entry - exit + 1).Select(c => MazeBuilder.CellToWorld(layout, c.X, c.Y)));

        double walked = 0;
        foreach (var waypoint in waypoints)
        {
            walked += World.Player.Position.DistanceTo(waypoint);
            if (!await Reach(waypoint))
            {
                _failures.Add($"{label}: jogador travou em {World.Player.Position} indo para {waypoint}");
                return;
            }
        }
        GD.Print($"  {label}: caminhou {walked:F0} m até {World.Player.Position:F0}");
    }

    private async Task<bool> Reach(Vector3 point)
    {
        World.Player.AutopilotTarget = point;
        for (int frame = 0; frame < 600 && World.Player.AutopilotTarget != null; frame++) await Frames(1);
        bool arrived = World.Player.AutopilotTarget == null && World.Player.Position.Y > -0.2f;
        World.Player.AutopilotTarget = null;
        return arrived;
    }
}
