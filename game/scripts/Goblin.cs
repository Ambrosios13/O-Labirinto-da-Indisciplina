using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Labirinto;

/// <summary>
/// O goblin companheiro. É imortal e não interfere: não tem vida nem colisão, não entra no grupo
/// de alvos e os inimigos não o veem. Anda do jeito dele, comenta, canta e assiste às lutas.
/// </summary>
public partial class Goblin : Node3D
{
    private enum Gait { Walk, Skip, March, Sneak, Wobble, Run }
    private enum Pose { Look, Sit, Dance, Jump, Scratch, Inspect, Cower }

    public WorldManager World { get; set; } = null!;
    /// <summary>A fala que está na tela, ou null.</summary>
    public string? Speaking { get; private set; }

    private readonly Queue<(string Text, Mood Mood)> _lines = new();
    private readonly Dictionary<string, List<string>> _bags = new();
    private readonly List<int> _songBag = new();
    private readonly RandomNumberGenerator _random = new();
    private Mood _mood;
    private float _lineTime, _quiet = 14, _walk, _time, _cheer, _decide, _still, _hurtCooldown, _victoryCooldown, _lastHealth = 100;
    private int _generation = 1, _alive;
    private bool _sawParry, _sawSkeleton, _scouting;
    private readonly HashSet<Chest> _pointed = new();
    private Chest? _chest;
    private static readonly string[] BossHints =
    {
        "O Carcereiro! Só o empurrão dá para aparar. Do resto, saia da frente!",
        "O Adiador! As marcas no chão explodem depois. Não fique parado em cima delas!",
        "As Máscaras! Algumas são falsas: um golpe e somem. Ache a verdadeira.",
        "O Devorador! Quando ele inalar, role para o lado. Não deixe ele te puxar!",
        "O Dorminhoco! Os anéis do ronco você atravessa rolando. E quando ele cochilar... bata!",
        "O Espelho! Quando ele brilhar, não bata: o golpe volta para você.",
        "O Colecionador! A garra dele rouba curativos. Fique longe da mão dele!",
    };
    private bool _sawEnemy, _sawBoss, _sawEnraged, _sawBossDead, _sawSword, _warnedLow, _wasDead, _wasFighting;

    // Movimento.
    private Gait _gait = Gait.Walk;
    private Pose _pose = Pose.Look;
    private Vector2 _escort = new(-1.6f, 2.8f); // (lado, à frente) em relação ao rumo do jogador
    private Vector3 _anchor, _heading = Vector3.Forward, _lastPlayer;
    private readonly List<Vector3> _trail = new();

    private Node3D _model = null!, _body = null!, _head = null!, _leftArm = null!, _rightArm = null!, _leftLeg = null!, _rightLeg = null!;

    public override void _Ready()
    {
        _random.Randomize();
        World.Player.Parried += () =>
        {
            if (_sawParry) return;
            _sawParry = true;
            Warn("Isso! Agora bata enquanto ele cambaleia: o golpe sai crítico!");
        };
        _model = new Node3D { Scale = Vector3.One * 1.25f };
        AddChild(_model);
        Node3D Part(Node3D parent, string mesh, Vector3 at)
        {
            var pivot = new Node3D { Position = at };
            parent.AddChild(pivot);
            pivot.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh(mesh) });
            return pivot;
        }
        _body = Part(_model, "companion_body", new Vector3(0, 0.3f, 0));
        _head = Part(_body, "companion_head", new Vector3(0, 0.37f, 0));
        _leftArm = Part(_body, "companion_arm", new Vector3(-0.17f, 0.3f, 0));
        _rightArm = Part(_body, "companion_arm", new Vector3(0.17f, 0.3f, 0));
        _leftLeg = Part(_model, "companion_leg", new Vector3(-0.08f, 0.3f, 0));
        _rightLeg = Part(_model, "companion_leg", new Vector3(0.08f, 0.3f, 0));
        var lantern = Part(_leftArm, "companion_lantern", new Vector3(0, -0.31f, -0.05f));
        var light = RoomFactory.Light(new Vector3(0, 0.31f, -0.14f), new Color("ffb860"), 5, 0.8f);
        Flicker.Add(light, 0.1f);
        lantern.AddChild(light);

        _lastPlayer = World.Player.GlobalPosition;
        GlobalPosition = _anchor = Beside(-1.45f, 2.6f);
        Say(Mood.Friendly,
            "Ah... finalmente abriu os olhos.",
            "Calma. Não, isto não é um sonho. Você foi trazido para um labirinto.",
            "Para voltar ao seu mundo, vai ter que derrotar o que vive nele.",
            "Não tem mapa. Siga a cor da pedra: quanto mais forte, mais perto de um guardião.",
            "Eu vou junto. Não luto, mas também não morro. Aperte T se quiser prosear.");
    }

    // ---------------------------------------------------------------- falas

    public void Say(Mood mood, params string[] lines)
    {
        foreach (var line in lines) _lines.Enqueue((line, mood));
    }

    /// <summary>Corta o que estava dizendo: há algo mais urgente.</summary>
    private void Warn(string line)
    {
        _lines.Clear();
        _lineTime = 0;
        _lines.Enqueue((line, Mood.Alert));
    }

    /// <summary>Sorteia uma fala do assunto, sem repetir até esgotar.</summary>
    private void Tell(GoblinTopic topic)
    {
        if (!_bags.TryGetValue(topic.Name, out var bag)) _bags[topic.Name] = bag = new List<string>();
        if (bag.Count == 0) bag.AddRange(topic.Lines);
        int index = _random.RandiRange(0, bag.Count - 1);
        Say(topic.Mood, bag[index]);
        bag.RemoveAt(index);
    }

    private void Sing()
    {
        if (_songBag.Count == 0) _songBag.AddRange(Enumerable.Range(0, GoblinLines.Songs.Length));
        int index = _random.RandiRange(0, _songBag.Count - 1);
        Say(Mood.Song, GoblinLines.Songs[_songBag[index]].Select(verse => $"♪ {verse} ♪").ToArray());
        _songBag.RemoveAt(index);
    }

    /// <summary>Puxa um assunto que combine com o momento.</summary>
    public void Chat()
    {
        if (_lines.Count > 0) { _lineTime = 0; return; } // apressa o que já está na fila
        _lineTime = 0;
        float roll = _random.Randf();
        var velocity = World.Player.Velocity with { Y = 0 };
        if (_still > 7 && roll < 0.35f) Tell(GoblinLines.Idle);
        else if (velocity.Length() > 6.5f && roll < 0.3f) Tell(GoblinLines.Running);
        else if (World.Player.GlobalPosition.DistanceTo(Labirinto.Cave.SpawnPoint) < 18 && roll < 0.35f) Tell(GoblinLines.Cave);
        else if (roll < 0.14f) Sing();
        else
        {
            GoblinTopic[] mix =
            {
                GoblinLines.Wicked, GoblinLines.Mystic, GoblinLines.Casual, GoblinLines.Memories,
                GoblinLines.Discipline, GoblinLines.Riddles, GoblinLines.Corridor,
            };
            Tell(mix[_random.RandiRange(0, mix.Length - 1)]);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        bool fighting = Watch(dt, out var threat);
        Talk(dt, fighting);
        Move(dt, fighting, threat);
    }

    /// <summary>Observa a partida e escolhe o que dizer. Devolve se há luta por perto.</summary>
    private bool Watch(float dt, out Vector3 threat)
    {
        var player = World.Player;
        var state = World.State;
        threat = player.GlobalPosition;
        _hurtCooldown -= dt;
        _victoryCooldown -= dt;
        if (World.Transitioning || state.Victory)
        {
            _wasDead |= player.Dead;
            _alive = 0;
            return false;
        }
        if (player.Dead) _wasDead = true;
        else if (_wasDead)
        {
            _wasDead = _warnedLow = false;
            Warn("Ei. Eu ainda tô aqui. Levanta e tenta de novo.");
        }

        if (state.Generation != _generation)
        {
            _generation = state.Generation;
            _sawBoss = _sawEnraged = _sawBossDead = _warnedLow = false;
            _trail.Clear();
            Warn(!state.HasSword ? "Mudou tudo de novo. Esqueça o caminho antigo."
                : state.FinalDefeated == 0 ? "Três sombras maiores. Com a espada, você precisa derrubar todas elas."
                : $"Menos uma. {(GameState.FinalBosses - state.FinalDefeated == 1 ? "Só falta a última!" : "Ainda faltam duas.")}");
        }
        if (state.SwordPending && !_sawSword)
        {
            _sawSword = true;
            Warn("A Espada do Discernimento! Pegue. Sem ela, os três últimos não caem.");
        }

        bool fighting = false;
        int alive = 0;
        foreach (var node in GetTree().GetNodesInGroup(Enemy.Group))
        {
            if (node is not Enemy enemy || enemy.Dead) continue;
            alive++;
            if (enemy.GlobalPosition.DistanceTo(player.GlobalPosition) > 9) continue;
            fighting = true;
            threat = enemy.GlobalPosition;
            if (enemy.Kind == EnemyKind.Skeleton && !_sawSkeleton)
            {
                _sawSkeleton = true;
                Warn("Esqueletos! Vêm em bando. Role para o lado e não deixe que te cerquem.");
            }
            else if (enemy.Kind == EnemyKind.Rastejante && !_sawEnemy)
            {
                _sawEnemy = true;
                Warn("Um rastejante! Clique para bater, segure para o golpe forte. Botão direito apara.");
            }
        }
        // Um a menos logo depois de uma luta: comemora.
        if (alive < _alive && _wasFighting && _victoryCooldown <= 0 && !player.Dead)
        {
            _victoryCooldown = 22;
            _cheer = 2;
            if (_lines.Count == 0 && _random.Randf() < 0.7f) { _lineTime = 0; Tell(GoblinLines.Victory); }
        }
        _alive = alive;

        if (player.Health < _lastHealth - 1 && !player.Dead && _hurtCooldown <= 0)
        {
            _hurtCooldown = 16;
            if (_lines.Count == 0) { _lineTime = 0; Tell(GoblinLines.Hurt); }
        }
        _lastHealth = player.Health;

        if (World.Boss is { } boss && IsInstanceValid((GodotObject)boss))
        {
            if (boss.Awake)
            {
                fighting = true;
                threat = boss.GlobalPosition;
                if (!_sawBoss)
                {
                    _sawBoss = true;
                    Warn(BossHints[boss.BossId]);
                }
                if (boss.Enraged && !_sawEnraged)
                {
                    _sawEnraged = true;
                    Warn(boss.BossId == 0 ? "A gaiola quebrou! Faça a investida dele bater num pilar!" : "Ficou furioso! Agora tudo vem mais rápido. Respira e rola.");
                }
            }
            if (boss.Dead && !_sawBossDead)
            {
                _sawBossDead = true;
                _cheer = 4;
                Warn("Caiu! Eu sabia. Quer dizer... eu torcia.");
            }
        }

        if (!_warnedLow && !player.Dead && player.Health < 35)
        {
            _warnedLow = true;
            Warn("Você está nas últimas! Recue e respire.");
        }
        _wasFighting = fighting;
        return fighting;
    }

    private void Talk(float dt, bool fighting)
    {
        _cheer -= dt;
        if (World.Transitioning || World.State.Victory)
        {
            World.Hud.SetSpeech(null);
            return;
        }
        _lineTime -= dt;
        if (_lineTime <= 0)
        {
            if (_lines.Count > 0)
            {
                (Speaking, _mood) = _lines.Dequeue();
                _lineTime = 1.8f + Speaking.Length * 0.055f;
                Sfx.Play(World, _mood == Mood.Song ? "sing" : "babble", GlobalPosition + Vector3.Up, -2);
            }
            else Speaking = null;
        }
        World.Hud.SetSpeech(Speaking, _mood);

        // Depois de um tempo calado, puxa conversa (nunca no meio da luta).
        if (Speaking != null || _lines.Count > 0 || fighting) return;
        _quiet -= dt;
        if (_quiet > 0) return;
        _quiet = _random.RandfRange(12, 22);
        if (World.Boss is { Dead: false } boss && IsInstanceValid((GodotObject)boss) &&
            World.Player.GlobalPosition.DistanceTo(boss.Home) < 40) Tell(GoblinLines.Arena);
        else Chat();
    }

    // ---------------------------------------------------------------- movimento

    private Vector3 Right => _heading.Cross(Vector3.Up);

    /// <summary>Ponto ao lado e à frente do jogador, no chão e sem atravessar paredes.</summary>
    private Vector3 Beside(float side, float ahead)
    {
        var player = World.Player;
        var from = player.GlobalPosition + Vector3.Up * 0.9f;
        var to = from + Right * side + _heading * ahead;
        if (!IsInsideTree()) return to;
        if (Blocked(from, to, out var hit)) to = hit + (from - hit).Normalized() * Mathf.Min(0.45f, from.DistanceTo(hit));
        return OnFloor(to);
    }

    private bool Blocked(Vector3 from, Vector3 to, out Vector3 hit)
    {
        var result = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, Player.WorldLayer));
        hit = result.Count > 0 ? (Vector3)result["position"] : to;
        return result.Count > 0;
    }

    private Vector3 OnFloor(Vector3 at)
    {
        at.Y = Blocked(at + Vector3.Up, at + Vector3.Down * 4, out var floor) ? floor.Y : World.Player.GlobalPosition.Y;
        return at;
    }

    /// <summary>Um baú fechado à vista, a menos de 16 m.</summary>
    private Chest? SpotChest()
    {
        foreach (var chest in World.Chests)
        {
            if (!IsInstanceValid(chest) || chest.Opened || chest.GlobalPosition.DistanceTo(World.Player.GlobalPosition) > 16) continue;
            if (Blocked(World.Player.GlobalPosition + Vector3.Up * 1.2f, chest.GlobalPosition + Vector3.Up * 1.2f, out _)) continue;
            if (_pointed.Add(chest)) Say(Mood.Friendly, "Um baú! Ali, ó. Chega perto e aperte E.");
            return chest;
        }
        return null;
    }

    private void Decide(bool fighting, bool moving)
    {
        _scouting = false;
        float roll = _random.Randf(), side = _random.Randf() < 0.65f ? -1 : 1;
        if (fighting)
        {
            // Assiste da beirada, trocando de lado, pulando ou se encolhendo.
            _decide = _random.RandfRange(1.4f, 3.2f);
            _gait = roll < 0.5f ? Gait.Run : roll < 0.75f ? Gait.Skip : Gait.Sneak;
            _escort = new Vector2(side * _random.RandfRange(2.8f, 3.6f), _random.RandfRange(0.6f, 3.0f));
            _pose = roll < 0.3f ? Pose.Jump : roll < 0.55f ? Pose.Cower : Pose.Look;
        }
        else if (moving && roll < 0.3f)
        {
            // Batedor: corre na frente ou entra num corredor lateral e espera ali.
            _scouting = true;
            _decide = _random.RandfRange(4, 8);
            _gait = _random.Randf() < 0.5f ? Gait.Run : Gait.Skip;
            var from = World.Player.GlobalPosition + Vector3.Up * 0.9f;
            var way = _heading.Rotated(Vector3.Up, _random.RandfRange(-1.6f, 1.6f));
            var to = from + way * _random.RandfRange(6, 12);
            if (Blocked(from, to, out var hit)) to = hit - way * 0.6f;
            _anchor = OnFloor(to);
            _pose = _random.Randf() < 0.5f ? Pose.Look : Pose.Inspect;
            return;
        }
        else if (moving)
        {
            _decide = _random.RandfRange(3, 7);
            _gait = roll < 0.28f ? Gait.Walk : roll < 0.48f ? Gait.Skip : roll < 0.62f ? Gait.March
                : roll < 0.74f ? Gait.Sneak : roll < 0.87f ? Gait.Wobble : Gait.Run;
            float where = _random.Randf();
            _escort = where < 0.4f ? new Vector2(side * 1.7f, 2.8f)           // ao lado
                : where < 0.65f ? new Vector2(side * 0.9f, 5.0f)              // batedor, à frente
                : where < 0.85f ? new Vector2(side * 2.2f, 1.2f)              // na beira da visão
                : new Vector2(side * 1.1f, -1.6f);                            // ficou para trás
        }
        else
        {
            // Parado: passeia pela vizinhança em pontos fixos do mundo e arranja o que fazer.
            _decide = _random.RandfRange(3.5f, 6.5f);
            _gait = roll < 0.4f ? Gait.Walk : roll < 0.6f ? Gait.Skip : roll < 0.8f ? Gait.Sneak : Gait.Wobble;
            var look = World.Player.Forward with { Y = 0 };
            float angle = _random.RandfRange(0.28f, 0.95f) * side;
            var spot = World.Player.GlobalPosition + look.Normalized().Rotated(Vector3.Up, angle) * _random.RandfRange(2.6f, 5.5f);
            var from = World.Player.GlobalPosition + Vector3.Up * 0.9f;
            var to = spot with { Y = from.Y };
            if (Blocked(from, to, out var hit)) to = hit + (from - hit).Normalized() * 0.5f;
            _anchor = OnFloor(to);
            float act = _random.Randf();
            _pose = act < 0.24f ? Pose.Look : act < 0.40f ? Pose.Sit : act < 0.56f ? Pose.Dance
                : act < 0.68f ? Pose.Jump : act < 0.82f ? Pose.Scratch : Pose.Inspect;
        }
    }

    private void Move(float dt, bool fighting, Vector3 threat)
    {
        var player = World.Player;
        var step = (player.GlobalPosition - _lastPlayer) with { Y = 0 };
        _lastPlayer = player.GlobalPosition;
        bool moving = step.Length() > dt * 0.8f && step.Length() < 2;
        _still = moving ? 0 : _still + dt;
        if (moving) _heading = _heading.Lerp(step.Normalized(), 1 - Mathf.Exp(-4 * dt)).Normalized();
        else if (fighting) _heading = (player.Forward with { Y = 0 }).Normalized();

        // Rastro do jogador, para dar a volta nas esquinas em vez de atravessar a parede.
        if (_trail.Count == 0 || _trail[^1].DistanceTo(player.GlobalPosition) > 0.8f) _trail.Add(player.GlobalPosition);
        if (_trail.Count > 40) _trail.RemoveAt(0);

        _decide -= dt;
        bool escorting = fighting || _still < 0.8f;
        // Saiu andando (ou ficou muito longe do ponto onde brincava): decide de novo.
        // Baú por perto: vai até lá e mostra.
        if (!fighting && _chest == null) _chest = SpotChest();
        if (_chest != null && (!IsInstanceValid(_chest) || _chest.Opened || fighting || _chest.GlobalPosition.DistanceTo(player.GlobalPosition) > 18)) _chest = null;
        if (_chest != null)
        {
            escorting = false;
            _anchor = OnFloor(_chest.GlobalPosition + (player.GlobalPosition - _chest.GlobalPosition).Normalized() * 1.3f);
            _pose = Pose.Inspect;
            _gait = Gait.Run;
            _decide = 1;
        }
        else if (_scouting) escorting = fighting;
        if (_decide <= 0 || (!escorting && _chest == null && _anchor.DistanceTo(player.GlobalPosition) > (_scouting ? 14 : 9)) || (escorting && !fighting && _pose is Pose.Sit))
        {
            Decide(fighting, escorting);
            if (escorting && !fighting) _pose = Pose.Look;
        }

        var before = GlobalPosition;
        var target = escorting ? Beside(_escort.X, _escort.Y) : _anchor;
        if (escorting && _gait == Gait.Wobble) target += Right * (Mathf.Sin(_time * 2.6f) * 0.8f);

        var eye = Vector3.Up * 0.6f;
        if (before.DistanceTo(player.GlobalPosition) > 24) GlobalPosition = Beside(_escort.X, _escort.Y); // reaparece ao lado
        else
        {
            var aim = target;
            if (Blocked(before + eye, target + eye, out _))
                for (int i = _trail.Count - 1; i >= 0; i--)
                    if (!Blocked(before + eye, _trail[i] + eye, out _)) { aim = _trail[i]; break; }

            float distance = before.DistanceTo(aim);
            float limit = _gait switch { Gait.Run => 9, Gait.Skip => 4.5f, Gait.Sneak => 2.2f, Gait.Wobble => 3, _ => 3.5f };
            if (escorting) limit = Mathf.Max(limit, player.Velocity.Length() * 1.05f);
            if (distance > 4) limit = 10;
            var next = before + ((aim - before) * (1 - Mathf.Exp(-3 * dt))).LimitLength(limit * dt);

            // Nunca em cima do jogador.
            var away = (next - player.GlobalPosition) with { Y = 0 };
            if (away.Length() < 1.4f && away.Length() > 0.01f)
                next += away.Normalized() * (1.4f - away.Length()) * Mathf.Min(1, dt * 6);
            GlobalPosition = next;
        }

        var moved = (GlobalPosition - before) with { Y = 0 };
        float speed = dt > 0 ? moved.Length() / dt : 0;
        Animate(dt, speed, moved, fighting, threat);
    }

    private void Animate(float dt, float speed, Vector3 moved, bool fighting, Vector3 threat)
    {
        var player = World.Player;
        bool walking = speed > 0.35f, talking = Speaking != null, cheering = _cheer > 0;
        bool singing = talking && _mood == Mood.Song;
        var gait = speed > 6 ? Gait.Run : _gait;

        var face = walking ? moved : (fighting ? threat : player.GlobalPosition) - GlobalPosition;
        float turn = 9;
        var pose = cheering ? Pose.Jump : singing ? Pose.Dance : _pose;

        _walk += dt * Mathf.Min(speed, 7) * (gait switch { Gait.Run => 3.2f, Gait.Sneak => 3.6f, Gait.March => 3.4f, _ => 4.2f });
        float swing = Mathf.Sin(_walk) * Mathf.Min(speed / 2, 1);

        // Valores de repouso; cada jeito de andar ou fazer altera os seus.
        float hop = 0, squash = 1, lean = Mathf.Sin(_time * 2.2f) * 0.03f, roll = 0, twist = 0;
        float headPitch = 0.05f, headYaw = 0, headRoll = 0;
        float legLeft = 0, legRight = 0, armLeft = 0.55f, armRight = 0;
        var offset = Vector3.Zero;

        if (walking)
        {
            legLeft = swing * 0.8f;
            legRight = -swing * 0.8f;
            armRight = swing * 0.7f;
            armLeft = 0.55f - swing * 0.15f;
            hop = Mathf.Abs(swing) * 0.05f;
            switch (gait)
            {
                case Gait.Skip: hop = Mathf.Abs(Mathf.Sin(_walk * 0.5f)) * 0.3f; armRight = 0.8f + swing; roll = swing * 0.1f; break;
                case Gait.March: legLeft *= 1.6f; legRight *= 1.6f; armRight = swing * 1.6f; lean = 0.1f; headPitch = -0.15f; break;
                case Gait.Sneak: squash = 0.8f; lean = -0.5f; headPitch = 0.45f; armRight = 1.1f + swing * 0.3f; headYaw = Mathf.Sin(_time * 3) * 0.5f; break;
                case Gait.Wobble: roll = Mathf.Sin(_time * 5.2f) * 0.22f; headRoll = -roll; armRight = 1.4f + swing; break;
                case Gait.Run: lean = -0.4f; headPitch = 0.3f; armRight = swing * 1.5f; hop = Mathf.Abs(swing) * 0.12f; break;
            }
        }
        else
        {
            switch (pose)
            {
                case Pose.Sit:
                    offset.Y = -0.28f; legLeft = legRight = 1.5f; lean = 0.15f; armLeft = 1.0f; armRight = 0.3f;
                    headYaw = Mathf.Sin(_time * 0.9f) * 0.4f;
                    break;
                case Pose.Dance:
                    twist = Mathf.Sin(_time * 3.2f) * 1.1f; hop = Mathf.Abs(Mathf.Sin(_time * 6.4f)) * 0.16f; roll = Mathf.Sin(_time * 3.2f) * 0.2f;
                    armRight = 2.2f + Mathf.Sin(_time * 6.4f) * 0.6f; armLeft = 1.4f; legLeft = Mathf.Max(0, Mathf.Sin(_time * 6.4f)); legRight = Mathf.Max(0, -Mathf.Sin(_time * 6.4f));
                    break;
                case Pose.Jump:
                    float leap = Mathf.Abs(Mathf.Sin(_time * 5));
                    hop = leap * 0.38f; armRight = 2.7f; armLeft = 1.6f; legLeft = legRight = leap * 0.5f; headPitch = -0.2f;
                    break;
                case Pose.Scratch:
                    armRight = 2.55f + Mathf.Sin(_time * 14) * 0.12f; headRoll = 0.25f; headPitch = 0.18f;
                    break;
                case Pose.Inspect:
                    squash = 0.88f; lean = -0.55f; headPitch = 0.2f; headYaw = Mathf.Sin(_time * 1.7f) * 0.35f; headRoll = Mathf.Sin(_time * 1.1f) * 0.2f; armRight = 0.9f;
                    face = GlobalPosition - player.GlobalPosition; // de costas, examinando algo
                    break;
                case Pose.Cower:
                    squash = 0.72f; lean = -0.35f; armRight = 2.8f; armLeft = 2.2f; headPitch = 0.35f; roll = Mathf.Sin(_time * 30) * 0.03f;
                    break;
                default:
                    headYaw = Mathf.Sin(_time * 1.3f) * 0.7f; headPitch = Mathf.Sin(_time * 0.7f) * 0.1f;
                    break;
            }
        }
        if (talking && pose is not Pose.Cower)
        {
            headPitch += Mathf.Sin(_time * 11) * 0.08f;
            if (!walking && pose is Pose.Look)
            {
                headYaw = 0; headRoll = Mathf.Sin(_time * 3) * 0.12f;
                armRight = 1.1f + Mathf.Sin(_time * 7) * 0.5f;
                face = player.GlobalPosition - GlobalPosition;
            }
        }

        if (face.X * face.X + face.Z * face.Z > 0.01f)
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-face.X, -face.Z), 1 - Mathf.Exp(-turn * dt)), 0);

        float blend = 1 - Mathf.Exp(-12 * dt);
        static void Turn(Node3D part, Vector3 to, float blend) => part.Rotation = part.Rotation.Lerp(to, blend);
        _model.Position = _model.Position.Lerp(offset + new Vector3(0, hop, 0), 1 - Mathf.Exp(-20 * dt));
        _model.Scale = _model.Scale.Lerp(new Vector3(1.25f, 1.25f * squash, 1.25f), blend);
        Turn(_leftLeg, new Vector3(legLeft, 0, 0), blend);
        Turn(_rightLeg, new Vector3(legRight, 0, 0), blend);
        Turn(_body, new Vector3(lean, twist, roll), blend);
        Turn(_head, new Vector3(headPitch, headYaw, headRoll), blend);
        // O braço esquerdo segura a lanterna; o direito gesticula.
        Turn(_leftArm, new Vector3(armLeft, 0, -0.18f), blend);
        Turn(_rightArm, new Vector3(armRight, 0, 0.2f), blend);
    }
}
