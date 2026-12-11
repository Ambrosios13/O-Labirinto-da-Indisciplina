using System.Collections.Generic;
using Godot;

namespace Labirinto;

/// <summary>
/// O goblin companheiro. É imortal e não interfere: não tem vida nem colisão, não entra no grupo
/// de alvos e os inimigos não o veem. Segue o jogador, comenta o que acontece e assiste às lutas.
/// </summary>
public partial class Goblin : Node3D
{
    public WorldManager World { get; set; } = null!;
    /// <summary>A fala que está na tela, ou null.</summary>
    public string? Speaking { get; private set; }

    private readonly Queue<string> _lines = new();
    private float _lineTime, _walk, _time, _cheer;
    private int _generation = 1;
    private bool _sawEnemy, _sawBoss, _sawEnraged, _sawBossDead, _sawSword, _warnedLow, _wasDead;
    private Node3D _model = null!, _body = null!, _head = null!, _leftArm = null!, _rightArm = null!, _leftLeg = null!, _rightLeg = null!;

    public override void _Ready()
    {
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

        GlobalPosition = Desired(false);
        Say("Ah... finalmente abriu os olhos.",
            "Calma. Não, isto não é um sonho. Você foi trazido para um labirinto.",
            "Para voltar ao seu mundo, vai ter que derrotar o que vive nele.",
            "Não tem mapa. Siga a cor da pedra: quanto mais forte, mais perto de um guardião.",
            "Eu vou junto. Não luto, mas também não morro.");
    }

    public void Say(params string[] lines)
    {
        foreach (var line in lines) _lines.Enqueue(line);
    }

    /// <summary>Corta o que estava dizendo: há algo mais urgente.</summary>
    private void Warn(string line)
    {
        _lines.Clear();
        _lineTime = 0;
        _lines.Enqueue(line);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        var player = World.Player;
        bool fighting = Watch(out var threat);
        Talk(dt);
        Follow(dt, fighting, threat);
    }

    /// <summary>Observa a partida e escolhe o que dizer. Devolve se há luta por perto.</summary>
    private bool Watch(out Vector3 threat)
    {
        var player = World.Player;
        var state = World.State;
        threat = player.GlobalPosition;
        if (World.Transitioning || state.Victory)
        {
            _wasDead |= player.Dead;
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
        foreach (var node in GetTree().GetNodesInGroup(Enemy.Group))
        {
            if (node is not Enemy enemy || enemy.Dead || enemy.GlobalPosition.DistanceTo(player.GlobalPosition) > 9) continue;
            fighting = true;
            threat = enemy.GlobalPosition;
            if (_sawEnemy) break;
            _sawEnemy = true;
            Warn("Um rastejante! Clique para bater, segure para o golpe forte. Botão direito apara.");
        }

        if (World.Boss is { } boss && IsInstanceValid(boss))
        {
            if (boss.Awake)
            {
                fighting = true;
                threat = boss.GlobalPosition;
                if (!_sawBoss)
                {
                    _sawBoss = true;
                    Warn("O Carcereiro! Só o empurrão dá para aparar. Do resto, saia da frente!");
                }
                if (boss.Enraged && !_sawEnraged)
                {
                    _sawEnraged = true;
                    Warn("A gaiola quebrou! Faça a investida dele bater num pilar!");
                }
            }
            if (boss.Dead && !_sawBossDead)
            {
                _sawBossDead = true;
                _cheer = 3;
                Warn("Caiu! Eu sabia. Quer dizer... eu torcia.");
            }
        }

        if (!_warnedLow && !player.Dead && player.Health < 35)
        {
            _warnedLow = true;
            Warn("Você está nas últimas! Recue e respire.");
        }
        return fighting;
    }

    private void Talk(float dt)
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
            Speaking = _lines.Count > 0 ? _lines.Dequeue() : null;
            if (Speaking != null)
            {
                _lineTime = 1.8f + Speaking.Length * 0.055f;
                Sfx.Play(World, "babble", GlobalPosition + Vector3.Up, -2);
            }
        }
        World.Hud.SetSpeech(Speaking);
    }

    /// <summary>Lugar ao lado do jogador, no canto da visão; recua para a beirada durante a luta.</summary>
    private Vector3 Desired(bool fighting)
    {
        var player = World.Player;
        var offset = fighting ? new Vector3(-3.1f, 0, -2.4f) : new Vector3(-1.45f, 0, -2.6f);
        var from = player.GlobalPosition + Vector3.Up * 0.9f;
        var to = from + offset.Rotated(Vector3.Up, player.GlobalRotation.Y);
        if (!IsInsideTree()) return to;

        // Não atravessa paredes: para um pouco antes delas.
        var space = GetWorld3D().DirectSpaceState;
        var wall = space.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, Player.WorldLayer));
        if (wall.Count > 0)
        {
            var hit = (Vector3)wall["position"];
            to = hit + (from - hit).Normalized() * Mathf.Min(0.45f, from.DistanceTo(hit));
        }
        var floor = space.IntersectRay(PhysicsRayQueryParameters3D.Create(to + Vector3.Up, to + Vector3.Down * 4, Player.WorldLayer));
        to.Y = floor.Count > 0 ? ((Vector3)floor["position"]).Y : player.GlobalPosition.Y;
        return to;
    }

    private void Follow(float dt, bool fighting, Vector3 threat)
    {
        var player = World.Player;
        var target = Desired(fighting);
        var before = GlobalPosition;
        // Teleporte, morte ou queda de boss: reaparece ao lado do jogador.
        if (before.DistanceTo(player.GlobalPosition) > 12) GlobalPosition = target;
        else
        {
            var step = (target - before) * (1 - Mathf.Exp(-3.5f * dt));
            GlobalPosition = before + step.LimitLength(11 * dt);
        }

        var moved = (GlobalPosition - before) with { Y = 0 };
        float speed = dt > 0 ? moved.Length() / dt : 0;
        var face = speed > 1.2f ? moved : (fighting ? threat : player.GlobalPosition) - GlobalPosition;
        if (face.X * face.X + face.Z * face.Z > 0.01f)
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-face.X, -face.Z), 1 - Mathf.Exp(-9 * dt)), 0);

        _walk += dt * Mathf.Min(speed, 6) * 4;
        float swing = Mathf.Sin(_walk) * Mathf.Min(speed / 2.5f, 1);
        bool talking = Speaking != null, cheering = _cheer > 0;
        float hop = cheering ? Mathf.Abs(Mathf.Sin(_time * 9)) * 0.25f : Mathf.Abs(swing) * 0.06f;
        _model.Position = new Vector3(0, hop, 0);

        float blend = 1 - Mathf.Exp(-12 * dt);
        static void Turn(Node3D part, Vector3 to, float blend) => part.Rotation = part.Rotation.Lerp(to, blend);
        Turn(_leftLeg, new Vector3(swing * 0.8f, 0, 0), blend);
        Turn(_rightLeg, new Vector3(-swing * 0.8f, 0, 0), blend);
        Turn(_body, new Vector3(speed > 3 ? -0.22f : fighting ? 0.12f : Mathf.Sin(_time * 2.2f) * 0.03f, 0, 0), blend);
        Turn(_head, new Vector3(talking ? Mathf.Sin(_time * 11) * 0.08f : 0.05f, 0, talking ? Mathf.Sin(_time * 3) * 0.1f : 0), blend);
        // O braço esquerdo segura a lanterna; o direito gesticula.
        Turn(_leftArm, new Vector3(0.55f - swing * 0.15f, 0, -0.18f), blend);
        float gesture = cheering ? 2.7f : talking ? 1.1f + Mathf.Sin(_time * 7) * 0.5f : fighting ? 0.9f : swing * 0.6f;
        Turn(_rightArm, new Vector3(gesture, 0, 0.2f), blend);
    }
}
