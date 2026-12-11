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
    /// <summary>Bosses vivos neste labirinto (um por arena).</summary>
    public List<IBoss> BossNodes { get; } = new();
    /// <summary>O boss que importa agora: o acordado, ou o da arena mais próxima.</summary>
    public IBoss? Boss => BossNodes.Where(b => IsInstanceValid((GodotObject)b))
        .OrderBy(b => b.Awake ? 0 : 1).ThenBy(b => b.Home.DistanceSquaredTo(Player.GlobalPosition)).FirstOrDefault();
    public Warden? Warden => BossNodes.OfType<Warden>().FirstOrDefault(IsInstanceValid);
    public List<Chest> Chests { get; } = new();
    private float _bandage = -1;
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
        var chestSpots = new List<(Vector3 Position, float Yaw, ulong Hash)>();
        Maze = MazeBuilder.Build(Layout, anchors, chestSpots);
        AddChild(Maze);
        Chests.Clear();
        foreach (var (position, yaw, hash) in chestSpots) AddChest(position, yaw, Inventory.Loot(hash >> 8, false));
        LastBuildMs = watch.Elapsed.TotalMilliseconds;

        _lamps.SetAnchors(anchors);
        Enemies.SetLayout(Layout);
        Hud.SetLayout(Layout);
        SpawnBoss();
        GD.Print($"Geração {State.Generation}: seed {seed}, {State.ActiveBosses.Count()} arena(s), " +
                 $"lógica {LastGenerationMs:F0} ms, cena {LastBuildMs:F0} ms");
    }

    private Chest AddChest(Vector3 position, float yaw, Item[] loot)
    {
        var chest = new Chest { Position = position, Rotation = new Vector3(0, yaw, 0), Loot = loot };
        chest.Looted += c =>
        {
            foreach (var item in c.Loot) State.Items.Add(item);
            Hud.SetMessage($"Baú: {Inventory.Describe(c.Loot)}");
            GetTree().CreateTimer(3).Timeout += () => Hud.SetMessage("");
        };
        Maze.AddChild(chest);
        Chests.Add(chest);
        return chest;
    }

    private void SpawnBoss()
    {
        BossNodes.Clear();
        Sword = null;
        foreach (var room in Layout.Rooms)
        {
            if (room.Kind != RoomKind.Arena) continue;
            var home = MazeBuilder.CellToWorld(Layout, room.CenterX, room.CenterY) + new Vector3(0, 0.4f, 0);
            CharacterBody3D node = room.BossId switch
            {
                0 => new Warden { Player = Player, Home = home },
                1 => new Adiador { BossId = 1, Player = Player, World = this, Home = home },
                2 => new Mascaras { BossId = 2, Player = Player, World = this, Home = home },
                3 => new Devorador { BossId = 3, Player = Player, World = this, Home = home },
                4 => new Dorminhoco { BossId = 4, Player = Player, World = this, Home = home },
                5 => new Espelho { BossId = 5, Player = Player, World = this, Home = home },
                _ => new Colecionador { BossId = 6, Player = Player, World = this, Home = home },
            };
            node.Position = home;
            var boss = (IBoss)node;
            int id = room.BossId;
            boss.Slain += () => _ = BossSlain(id, boss);
            if (node is Colecionador collector)
                collector.Stole += () =>
                {
                    if (!State.Items.Take(Item.Curativo)) return;
                    Hud.SetMessage("O Colecionador roubou um curativo!");
                    GetTree().CreateTimer(2.5).Timeout += () => Hud.SetMessage("");
                };
            Maze.AddChild(node);
            BossNodes.Add(boss);
        }
    }

    /// <summary>Deixa a queda do boss ser vista antes de o labirinto reagir. Fica um baú de recompensa.</summary>
    private async Task BossSlain(int bossId, IBoss boss)
    {
        Hud.SetMessage($"{Bosses.All[bossId].Name} caiu.");
        var reward = AddChest(boss.Home with { Y = 0 } + new Vector3(0, 0, -3), 0, Inventory.Loot((ulong)bossId * 7919, true));
        reward.Open();
        await ToSignal(GetTree().CreateTimer(3.5), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid((GodotObject)boss)) await DefeatBoss(bossId);
    }

    /// <summary>Usa um item do inventário (curativo, elixir, pedra).</summary>
    private void Use(Item item)
    {
        if (Player.Dead || Transitioning || !Player.ControlsEnabled) return;
        if (item == Item.Curativo && (_bandage >= 0 || Player.Health >= Player.MaxHealth)) return;
        if (!State.Items.Take(item))
        {
            Hud.SetMessage($"Sem {Inventory.Names[(int)item].ToLower()}.");
            GetTree().CreateTimer(1.5).Timeout += () => Hud.SetMessage("");
            return;
        }
        switch (item)
        {
            case Item.Curativo:
                _bandage = 0; // enfaixa por um instante (devagar) e então cura
                Sfx.Play(Player, "block", null, -10);
                break;
            case Item.Elixir:
                Player.Invigorate(Inventory.ElixirSeconds);
                Effects.Burst(Player.GetParent(), Player.GlobalPosition + Vector3.Up, new Color("7fdf6a"), 30, 4);
                Sfx.Play(Player, "pickup", null, -6);
                break;
            case Item.Pedra:
                Player.Combat.Sharpen(Inventory.PedraSeconds);
                Effects.Burst(Player.GetParent(), Player.Avatar.WeaponPoint, new Color("ffe0a0"), 40, 5);
                Sfx.Play(Player, "clang", null, -4);
                break;
        }
    }

    private Chest? NearestChest() => Chests
        .Where(c => IsInstanceValid(c) && !c.Opened && c.GlobalPosition.DistanceTo(Player.GlobalPosition) < Chest.Reach)
        .OrderBy(c => c.GlobalPosition.DistanceTo(Player.GlobalPosition)).FirstOrDefault();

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
        Hud.SetMessage(arriving + "\nO mapa escureceu: o labirinto mudou.");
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
            case Key.M:
                Hud.MapVisible = !Hud.MapVisible;
                break;
            case Key.E when NearestChest() is { } chest && !Transitioning:
                chest.Open();
                break;
            case Key.Q:
                Use(Item.Curativo);
                break;
            case Key.R:
                Use(Item.Elixir);
                break;
            case Key.F:
                Use(Item.Pedra);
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
                   "WASD andar · Shift correr · E abrir baú · M mapa · T conversar · K derrotar boss (teste) · Esc soltar o mouse";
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
        var (cx, cy) = MazeBuilder.WorldToCell(Layout, Player.Position);
        Hud.Explore(cx, cy);
        Hud.SetPlayerPosition(Player.Position, Player.Rotation.Y, Config);
        if (Boss is { Awake: true } boss)
            Hud.SetBoss($"{Bosses.All[boss.BossId].Name}, {Bosses.All[boss.BossId].Title}", boss.Health / boss.MaxHealth);
        else Hud.SetBoss(null);

        // Curativo: enfaixa devagar por 0,7 s e cura.
        if (_bandage >= 0)
        {
            _bandage += (float)delta;
            Player.Slow(0.45f);
            if (_bandage >= 0.7f || Player.Dead)
            {
                if (!Player.Dead) Player.Heal(Inventory.CurativoHeal);
                _bandage = -1;
            }
        }
        var items = State.Items;
        string buffs = (Player.Vigor > 0 ? $"   fôlego {Player.Vigor:F0}s" : "") + (Player.Combat.Sharpened > 0 ? $"   amolada {Player.Combat.Sharpened:F0}s" : "");
        Hud.SetItems($"[Q] Curativo ×{items.Count(Item.Curativo)}   [R] Elixir ×{items.Count(Item.Elixir)}   [F] Pedra ×{items.Count(Item.Pedra)}{buffs}");
        Hud.SetPrompt(NearestChest() != null && !Transitioning ? "[E] abrir o baú" : "");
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
