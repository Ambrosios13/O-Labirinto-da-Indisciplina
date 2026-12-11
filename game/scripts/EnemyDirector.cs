using System.Collections.Generic;
using System.Linq;
using Godot;
using Labirinto.Maze;

namespace Labirinto;

/// <summary>
/// Cria os inimigos só perto do jogador, guia todos por um único mapa de distâncias
/// e limita quantos atacam ao mesmo tempo.
/// </summary>
public partial class EnemyDirector : Node3D
{
    private const float SpawnDistance = 42, DespawnDistance = 75;
    private const int MaxAlive = 36, MaxAttackers = 3;
    /// <summary>Um grupo a cada tantas células de corredor.</summary>
    private const int CellsPerGroup = 6;
    /// <summary>Lugares dos membros de um grupo dentro do quadrado central da célula.</summary>
    private static readonly Vector3[] Formation =
    {
        new(0, 0, 0), new(1.2f, 0, 0.9f), new(-1.2f, 0, 0.9f), new(0.6f, 0, -1.2f), new(-0.6f, 0, -1.2f),
    };

    public Player Player { get; set; } = null!;
    public bool Enabled { get; set; } = true;

    private MazeLayout _layout = null!;
    private readonly List<(int Id, Vector3 Position, EnemyKind Kind)> _spawns = new();
    private readonly Dictionary<int, Enemy> _alive = new();
    private readonly HashSet<int> _killed = new();
    private int[] _flow = System.Array.Empty<int>();
    private int _flowCell = -1;
    private float _cooldown;

    public int SpawnCount => _spawns.Count;
    public int Kills => _killed.Count;

    public void SetLayout(MazeLayout layout)
    {
        _layout = layout;
        _killed.Clear();
        _spawns.Clear();
        _flowCell = -1;
        int cx = layout.Width / 2, cy = layout.Height / 2;
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                // Nada nasce nas salas nem nos arredores da gruta.
                if (layout.RoomAt(x, y) >= 0 || System.Math.Max(System.Math.Abs(x - cx), System.Math.Abs(y - cy)) < 5) continue;
                ulong hash = new DeterministicRandom(layout.Seed * 31 + (ulong)layout.Index(x, y)).NextULong();
                if (hash % CellsPerGroup != 0) continue;
                // 35%: horda de 3 a 5 esqueletos; 25%: bando misto; senão, 1 a 3 rastejantes.
                int group = (int)((hash >> 8) % 100);
                int members = group < 35 ? 3 + (int)((hash >> 16) % 3) : group < 60 ? 3 : 1 + (int)((hash >> 16) % 3);
                var center = MazeBuilder.CellToWorld(layout, x, y);
                for (int i = 0; i < members; i++)
                {
                    var kind = group < 35 || (group < 60 && i > 0) ? EnemyKind.Skeleton : EnemyKind.Rastejante;
                    _spawns.Add((layout.Index(x, y) * 8 + i, center + Formation[i], kind));
                }
            }
        Clear();
    }

    /// <summary>Remove os inimigos presentes; os que não morreram voltam a nascer.</summary>
    public void Clear()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        _alive.Clear();
    }

    /// <summary>Usado quando o jogador morre: todos voltam.</summary>
    public void Revive()
    {
        _killed.Clear();
        Clear();
    }

    public Enemy Spawn(Vector3 position, int id, EnemyKind? kind = null)
    {
        var enemy = new Enemy { Director = this, SpawnId = id, Kind = kind ?? EnemyKind.Rastejante, Position = position + new Vector3(0, 0.05f, 0) };
        _alive[id] = enemy;
        AddChild(enemy);
        return enemy;
    }

    public void ReportDeath(Enemy enemy)
    {
        _killed.Add(enemy.SpawnId);
        _alive.Remove(enemy.SpawnId);
    }

    /// <summary>O jogador entrou na gruta e este inimigo está do lado de fora.</summary>
    public bool PlayerIsSheltered(Enemy enemy) => InHub(Player.GlobalPosition) && !InHub(enemy.GlobalPosition);

    private bool InHub(Vector3 position)
    {
        var (x, y) = MazeBuilder.WorldToCell(_layout, position);
        return _layout.Rooms[0].Contains(x, y);
    }

    public bool MayAttack() => _alive.Values.Count(e => e.Attacking) < MaxAttackers;

    public bool CanSee(Enemy enemy)
    {
        var query = PhysicsRayQueryParameters3D.Create(
            enemy.GlobalPosition + Vector3.Up, Player.GlobalPosition + Vector3.Up, Player.WorldLayer);
        return enemy.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    /// <summary>Próximo ponto do caminho até o jogador. A gruta é refúgio: ninguém entra.</summary>
    public Vector3 NextStep(Enemy enemy)
    {
        var (x, y) = MazeBuilder.WorldToCell(_layout, enemy.GlobalPosition);
        if (!_layout.InBounds(x, y) || _flow.Length == 0) return enemy.GlobalPosition;
        int current = _layout.Index(x, y), next = _flow[current];
        if (next < 0) return enemy.GlobalPosition;
        if (next == current) return Player.GlobalPosition;
        int nx = next % _layout.Width, ny = next / _layout.Width;
        if (_layout.RoomAt(nx, ny) == 0) return enemy.GlobalPosition;

        var center = MazeBuilder.CellToWorld(_layout, x, y);
        var target = MazeBuilder.CellToWorld(_layout, nx, ny);
        // Antes de virar, volta ao eixo do corredor para não enroscar nas quinas.
        var step = (target - center).Normalized();
        var offset = (enemy.GlobalPosition - center) with { Y = 0 };
        float sideways = (offset - step * offset.Dot(step)).Length();
        return sideways > 1.2f ? center : target;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_layout == null) return;
        // Uma única busca a partir da célula do jogador serve para todos os inimigos.
        var (px, py) = MazeBuilder.WorldToCell(_layout, Player.GlobalPosition);
        if (_layout.InBounds(px, py) && _layout.Index(px, py) != _flowCell)
        {
            _flowCell = _layout.Index(px, py);
            _flow = _layout.Explore(_flowCell);
        }

        if ((_cooldown -= (float)delta) > 0) return;
        _cooldown = 0.4f;
        if (!Enabled) return;

        var from = Player.GlobalPosition;
        foreach (var (id, enemy) in _alive.ToList())
            if (enemy.GlobalPosition.DistanceTo(from) > DespawnDistance)
            {
                enemy.QueueFree();
                _alive.Remove(id);
            }

        foreach (var (id, position, kind) in _spawns)
        {
            if (_alive.Count >= MaxAlive) break;
            float distance = position.DistanceTo(from);
            // Longe o bastante para não aparecer na frente do jogador.
            if (distance > SpawnDistance || distance < 18 || _killed.Contains(id) || _alive.ContainsKey(id)) continue;
            Spawn(position, id, kind);
        }
    }
}
