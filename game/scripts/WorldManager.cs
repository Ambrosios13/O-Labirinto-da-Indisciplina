using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Labirinto.Maze;

namespace Labirinto;

/// <summary>
/// Ciclo de vida do mundo. "Persistent" (gruta e jogador) sobrevive a tudo;
/// "GeneratedMaze" é substituído quando um boss é derrotado.
/// </summary>
public partial class WorldManager : Node3D
{
    public MazeConfig Config { get; } = new();
    public GameState State { get; private set; } = null!;
    public MazeLayout Layout { get; private set; } = null!;
    public Player Player { get; private set; } = null!;
    public Cave Cave { get; private set; } = null!;
    public Hud Hud { get; private set; } = null!;
    public Node3D Maze { get; private set; } = null!;
    public double LastGenerationMs { get; private set; }
    public double LastBuildMs { get; private set; }
    public bool Transitioning { get; private set; }

    private LampLights _lamps = null!;
    private bool _developer;
    public EnemyDirector Enemies { get; private set; } = null!;
    private bool _showStats;
    public Warden? Boss { get; private set; }
    public SwordDrop? Sword { get; private set; }
    public Goblin Companion { get; private set; } = null!;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        int seedIndex = System.Array.IndexOf(args, "--seed");
        ulong seed = seedIndex >= 0 && seedIndex + 1 < args.Length ? ulong.Parse(args[seedIndex + 1]) : GD.Randi();
        State = new GameState { RunSeed = seed };

        AddEnvironment();
        var persistent = new Node3D { Name = "Persistent" };
        AddChild(persistent);
        Cave = GD.Load<PackedScene>("res://scenes/Cave.tscn").Instantiate<Cave>();
        persistent.AddChild(Cave);
        Player = GD.Load<PackedScene>("res://scenes/Player.tscn").Instantiate<Player>();
        persistent.AddChild(Player);
        _lamps = new LampLights { Target = Player };
        persistent.AddChild(_lamps);
        Enemies = new EnemyDirector { Name = "Enemies", Player = Player };
        persistent.AddChild(Enemies);
        Hud = new Hud();
        AddChild(Hud);
        Player.Died += () => _ = Respawn();
        Player.Parried += () => Hud.Flash(new Color(1, 0.9f, 0.55f));
        _developer = args.Contains("--dev");
        var drone = new AudioStreamPlayer { Stream = Sfx.Get("drone"), VolumeDb = -16, Autoplay = true };
        persistent.AddChild(drone);

        BuildMaze();
        Player.Teleport(Cave.SpawnPoint, 0);
        Companion = new Goblin { World = this, Name = "Goblin" };
        persistent.AddChild(Companion);

        if (args.Contains("--smoke-test")) AddChild(new SmokeTest { World = this });
        if (args.Contains("--screenshots")) AddChild(new ScreenshotTour { World = this });
        if (args.Contains("--benchmark")) AddChild(new Benchmark { World = this });
    }

    private void BuildMaze()
    {
        ulong seed = State.NextSeed();
        var watch = Stopwatch.StartNew();
        Layout = MazeGenerator.Generate(Config, seed, State.ActiveBosses);
        LastGenerationMs = watch.Elapsed.TotalMilliseconds;

        watch.Restart();
        var anchors = new List<Vector3>();
        Maze = MazeBuilder.Build(Layout, anchors);
        AddChild(Maze);
        LastBuildMs = watch.Elapsed.TotalMilliseconds;

        _lamps.SetAnchors(anchors);
        Enemies.SetLayout(Layout);
        Hud.SetLayout(Layout);
        SpawnBoss();
        GD.Print($"Geração {State.Generation}: seed {seed}, {State.ActiveBosses.Count()} arena(s), " +
                 $"lógica {LastGenerationMs:F0} ms, cena {LastBuildMs:F0} ms");
    }

    private void SpawnBoss()
    {
        Boss = null;
        Sword = null;
        foreach (var room in Layout.Rooms)
        {
            if (room.Kind != RoomKind.Arena || room.BossId != 0) continue;
            var home = MazeBuilder.CellToWorld(Layout, room.CenterX, room.CenterY) + new Vector3(0, 0.4f, 0);
            var boss = new Warden { Player = Player, Home = home, Position = home };
            boss.Slain += () => _ = BossSlain(room.BossId, boss);
            Maze.AddChild(boss);
            Boss = boss;
        }
    }

    /// <summary>Deixa a queda do boss ser vista antes de o labirinto reagir.</summary>
    private async Task BossSlain(int bossId, Warden boss)
    {
        Hud.SetMessage($"{Bosses.All[bossId].Name} caiu.");
        await ToSignal(GetTree().CreateTimer(3.5), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid(boss)) await DefeatBoss(bossId);
    }

    /// <summary>Morte: volta à gruta com o mesmo labirinto e os bosses já vencidos.</summary>
    public async Task Respawn()
    {
        if (Transitioning) return;
        Transitioning = true;
        Player.ControlsEnabled = false;
        Player.AutopilotTarget = null;
        Engine.TimeScale = 1;
        Hud.SetMessage("Você caiu.");
        await ToSignal(Hud.FadeTo(1), Tween.SignalName.Finished);
        Player.Teleport(Cave.SpawnPoint, 0);
        Player.Restore();
        Enemies.Revive();
        await ToSignal(Hud.FadeTo(0), Tween.SignalName.Finished);
        Player.ControlsEnabled = true;
        Transitioning = false;
        Hud.SetMessage("\"De novo? O labirinto agradece.\"");
        GetTree().CreateTimer(4).Timeout += () => Hud.SetMessage("");
    }

    /// <summary>Registra a derrota (real ou simulada com K) e decide o que vem depois.</summary>
    public async Task DefeatBoss(int bossId)
    {
        if (Transitioning || !State.Defeat(bossId)) return;
        if (State.Victory) await Win();
        else if (State.SwordPending) DropSword(bossId);
        else await Travel($"{Bosses.All[bossId].Name} derrotado. O labirinto se desfaz...", "Os caminhos mudaram.");
    }

    /// <summary>O quarto boss deixa a espada na arena onde caiu.</summary>
    private void DropSword(int bossId)
    {
        var room = Layout.Rooms.First(r => r.Kind == RoomKind.Arena && r.BossId == bossId);
        // Se a derrota foi simulada de longe, a espada aparece perto do jogador.
        var center = MazeBuilder.CellToWorld(Layout, room.CenterX, room.CenterY);
        bool near = center.DistanceTo(Player.Position) < 40;
        var at = near ? center : Player.Position + (Player.Forward with { Y = 0 }).Normalized() * 3;
        Sword = new SwordDrop { Player = Player, Position = at with { Y = 0.2f } };
        Sword.Collected += () => _ = CollectSword();
        Maze.AddChild(Sword);
        Sfx.Play(this, "pickup");
        Hud.SetMessage("Algo caiu. Pegue a Espada do Discernimento.");
    }

    private async Task CollectSword()
    {
        State.TakeSword();
        Player.Combat.HasSword = true;
        Sfx.Play(this, "pickup", null, 0);
        await Travel("A Espada do Discernimento é sua. Três sombras maiores despertam...",
            "Derrote os três finais.");
    }

    /// <summary>Volta à gruta e gera outro labirinto.</summary>
    private async Task Travel(string leaving, string arriving)
    {
        Transitioning = true;
        Player.ControlsEnabled = false;
        Player.AutopilotTarget = null;
        Engine.TimeScale = 1;
        Hud.SetMessage(leaving);
        await ToSignal(Hud.FadeTo(1), Tween.SignalName.Finished);

        // Primeiro o jogador vai para o chão da gruta; só depois as colisões antigas somem.
        Player.Teleport(Cave.SpawnPoint, 0);
        Player.Restore();
        Enemies.Clear();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        RemoveChild(Maze);
        Maze.QueueFree();
        BuildMaze();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        await ToSignal(Hud.FadeTo(0), Tween.SignalName.Finished);
        Player.ControlsEnabled = true;
        Transitioning = false;
        Hud.SetMessage(arriving);
        GetTree().CreateTimer(5).Timeout += () => Hud.SetMessage("");
    }

    private async Task Win()
    {
        Transitioning = true;
        Player.ControlsEnabled = false;
        Enemies.Enabled = false;
        Enemies.Clear();
        Hud.SetMessage("");
        Sfx.Play(this, "pickup", null, 0);
        await ToSignal(Hud.FadeTo(1), Tween.SignalName.Finished);
        Hud.ShowEnding("VOCÊ VENCEU\n\n\"Discernimento... era disso que se tratava.\"\n\nAperte Enter para começar de novo");
    }

    /// <summary>O boss ativo cuja arena está mais perto do jogador.</summary>
    private int? NearestBoss() => Layout.Rooms
        .Where(r => r.Kind == RoomKind.Arena)
        .OrderBy(r => MazeBuilder.CellToWorld(Layout, r.CenterX, r.CenterY).DistanceSquaredTo(Player.Position))
        .Select(r => (int?)r.BossId)
        .FirstOrDefault();

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.PhysicalKeycode)
        {
            case Key.T:
                Companion.Chat();
                break;
            case Key.Enter or Key.KpEnter when State.Victory:
                GetTree().ReloadCurrentScene();
                break;
            case Key.K when NearestBoss() is { } boss:
                _ = DefeatBoss(boss);
                break;
            case Key.M when _developer:
                Hud.MapVisible = !Hud.MapVisible;
                break;
            case Key.F3:
                _showStats = !_showStats;
                break;
        }
    }

    public override void _Process(double delta)
    {
        var goal = State.Victory ? "Vitória" : State.HasSword ? $"Espada do Discernimento: finais derrotados {State.FinalDefeated}/{GameState.FinalBosses}"
            : State.SwordPending ? "Pegue a espada" : $"Bosses derrotados: {State.FirstDefeated}/{GameState.FirstBosses}";
        var text = $"Labirinto da Indisciplina\n{goal}\n" +
                   "Clique: golpe (segure: forte) · Botão direito: bloquear (na hora certa: aparar) · Espaço: rolar (parado: passo atrás)\n" +
                   "WASD andar · Shift correr · T conversar · K derrotar boss (teste) · Esc soltar o mouse" +
                   (_developer ? " · M mapa" : "");
        if (_showStats)
        {
            var cell = MazeBuilder.WorldToCell(Layout, Player.Position);
            text += $"\nseed {Layout.Seed} · célula {cell.X},{cell.Y} · {Engine.GetFramesPerSecond()} FPS" +
                    $"\nlógica {LastGenerationMs:F0} ms · cena {LastBuildMs:F0} ms · " +
                    $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} draw calls";
        }
        Hud.SetInfo(text);
        Hud.SetCombat(Player.Health / Combat.CombatRules.MaxHealth, Player.Stamina / Combat.CombatRules.MaxStamina,
            Player.Combat.Charge, Player.DamageFlash);
        Hud.SetPlayerPosition(Player.Position, Config);
        if (Boss != null && IsInstanceValid(Boss) && Boss.Awake)
            Hud.SetBoss($"{Bosses.All[0].Name}, {Bosses.All[0].Title}", Boss.Health / Bosses.FirstHealth);
        else Hud.SetBoss(null);
    }

    private void AddEnvironment()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = new Color("05060a"),
                AmbientLightSource = Environment.AmbientSource.Color,
                // Pouca luz ambiente: quem ilumina são as chamas, e o escuro entre elas pesa.
                AmbientLightColor = new Color("6f7788"),
                AmbientLightEnergy = 0.32f,
                FogEnabled = true,
                FogLightColor = new Color("0d0f14"),
                FogDensity = 0.014f,
                // Névoa volumétrica: as chamas ganham halo e o ar do labirinto fica denso.
                VolumetricFogEnabled = true,
                VolumetricFogDensity = 0.016f,
                VolumetricFogAlbedo = new Color("b8b4ac"),
                VolumetricFogLength = 48,
                VolumetricFogAnisotropy = 0.45f,
                GlowEnabled = true,
                GlowIntensity = 0.9f,
                GlowBloom = 0.08f,
                GlowHdrThreshold = 0.9f,
                SsaoEnabled = true,
                SsaoRadius = 1.4f,
                SsaoIntensity = 2.2f,
                SsaoLightAffect = 0.2f,
                TonemapMode = Environment.ToneMapper.Agx,
                TonemapExposure = 1.15f,
            },
        });
    }
}
