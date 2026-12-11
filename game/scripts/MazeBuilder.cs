using System.Collections.Generic;
using Godot;
using Labirinto.Maze;

namespace Labirinto;

/// <summary>
/// Traduz um MazeLayout em cena. Os corredores são agrupados em blocos de 6 x 6 células:
/// cada bloco usa um MultiMesh por modelo e um único corpo de colisão.
/// </summary>
public static class MazeBuilder
{
    private const int ChunkCells = 6;
    private const float CorridorHeight = 6f, HalfWidth = 2.5f, WallThickness = 0.5f;
    private const float VisibleDistance = 150f;

    public static Vector3 CellToWorld(MazeLayout layout, float x, float y) =>
        new((x - layout.Width / 2) * layout.Config.CellSize, 0, (y - layout.Height / 2) * layout.Config.CellSize);

    public static (int X, int Y) WorldToCell(MazeLayout layout, Vector3 position) =>
        (Mathf.RoundToInt(position.X / layout.Config.CellSize) + layout.Width / 2,
         Mathf.RoundToInt(position.Z / layout.Config.CellSize) + layout.Height / 2);

    /// <summary>Escolhe o modelo canônico e quantos giros de 90 graus ele precisa.</summary>
    public static (string Name, int Quarters) ModuleFor(int mask)
    {
        var (name, canonical) = System.Numerics.BitOperations.PopCount((uint)mask) switch
        {
            1 => ("corridor_deadend", Dir.N),
            2 when mask == (Dir.N | Dir.S) || mask == (Dir.E | Dir.W) => ("corridor_straight", Dir.N | Dir.S),
            2 => ("corridor_corner", Dir.N | Dir.E),
            3 => ("corridor_tjunction", Dir.N | Dir.E | Dir.W),
            _ => ("corridor_cross", 15),
        };
        for (int quarters = 0; quarters < 4; quarters++)
            if (Dir.Rotate(canonical, quarters) == mask) return (name, quarters);
        throw new System.InvalidOperationException($"Máscara sem módulo: {mask}");
    }

    private static readonly string[] Props = { "prop_mushrooms", "prop_roots", "prop_bones" };

    /// <summary>Uma cor por boss: é como se reconhece a região sem mapa.</summary>
    public static readonly Color[] RegionColors =
    {
        new("d0523c"), new("3fb5a0"), new("c9a23a"), new("9a4fd0"),
        new("5a8ae0"), new("78b83a"), new("e07ab0"), new("e08030"),
    };

    private static int RegionOf(MazeLayout layout, Vector3 position)
    {
        int best = 0;
        float nearest = float.MaxValue;
        foreach (var room in layout.Rooms)
        {
            if (room.Kind != RoomKind.Arena) continue;
            float distance = CellToWorld(layout, room.CenterX, room.CenterY).DistanceSquaredTo(position);
            if (distance < nearest) (nearest, best) = (distance, room.BossId);
        }
        return best;
    }

    private static void ApplyRegions(MazeLayout layout)
    {
        var positions = new Vector3[16];
        var colors = new Vector3[16];
        int count = 0;
        foreach (var room in layout.Rooms)
        {
            if (room.Kind != RoomKind.Arena || count >= 16) continue;
            positions[count] = CellToWorld(layout, room.CenterX, room.CenterY);
            var color = RegionColors[room.BossId % RegionColors.Length];
            colors[count++] = new Vector3(color.R, color.G, color.B);
        }
        AssetLibrary.Stone.SetShaderParameter("region_pos", positions);
        AssetLibrary.Stone.SetShaderParameter("region_color", colors);
        AssetLibrary.Stone.SetShaderParameter("region_count", count);
    }

    public static Node3D Build(MazeLayout layout, List<Vector3> lampAnchors, List<(Vector3 Position, float Yaw, ulong Hash)>? chests = null)
    {
        var root = new Node3D { Name = "GeneratedMaze" };
        ApplyRegions(layout);
        AddGround(root, layout);

        var shapes = new Shapes();
        for (int cy = 0; cy < layout.Height; cy += ChunkCells)
            for (int cx = 0; cx < layout.Width; cx += ChunkCells)
                AddChunk(root, layout, cx, cy, shapes, lampAnchors, chests);

        foreach (var room in layout.Rooms)
        {
            AddRoomOccluder(root, layout, room);
            if (room.Kind == RoomKind.Arena) AddArena(root, layout, room);
        }
        return root;
    }

    /// <summary>
    /// As paredes de uma sala (gruta ou arena) escondem os corredores atrás delas. Quadriláteros 0,5 m
    /// para fora da parede, na rocha, com 6 m livres em volta de cada porta (portas no meio de cada lado).
    /// </summary>
    private static void AddRoomOccluder(Node3D root, MazeLayout layout, Room room)
    {
        float half = room.Size * layout.Config.CellSize / 2 + 0.5f, height = 12, door = 3;
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        for (int quarter = 0; quarter < 4; quarter++)
        {
            var basis = new Basis(Vector3.Up, -quarter * Mathf.Pi / 2);
            foreach (var (from, to) in new[] { (-half, -door), (door, half) })
            {
                int first = vertices.Count;
                vertices.Add(basis * new Vector3(from, 0, -half));
                vertices.Add(basis * new Vector3(to, 0, -half));
                vertices.Add(basis * new Vector3(to, height, -half));
                vertices.Add(basis * new Vector3(from, height, -half));
                indices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
        }
        var occluder = new ArrayOccluder3D();
        occluder.SetArrays(vertices.ToArray(), indices.ToArray());
        root.AddChild(new OccluderInstance3D { Occluder = occluder, Position = CellToWorld(layout, room.CenterX, room.CenterY), Name = $"Occluder{room.Kind}{room.BossId}" });
    }

    private static void AddGround(Node3D root, MazeLayout layout)
    {
        var size = new Vector3(layout.Width * layout.Config.CellSize, 1, layout.Height * layout.Config.CellSize);
        var body = new StaticBody3D { Position = new Vector3(0, -0.5f, 0) };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        root.AddChild(body);
    }

    private sealed class Shapes
    {
        /// <summary>Parede fechando o quadrado central (6 m para vedar as quinas).</summary>
        public readonly BoxShape3D Closed = new() { Size = new Vector3(HalfWidth * 2 + WallThickness * 2, CorridorHeight, WallThickness) };
        /// <summary>Lateral de um braço aberto.</summary>
        public readonly BoxShape3D Arm = new() { Size = new Vector3(WallThickness, CorridorHeight, 2.5f) };
    }

    private static void AddChunk(Node3D root, MazeLayout layout, int cx, int cy, Shapes shapes, List<Vector3> lampAnchors, List<(Vector3, float, ulong)>? chests)
    {
        var center = CellToWorld(layout, cx + (ChunkCells - 1) / 2f, cy + (ChunkCells - 1) / 2f);
        var chunk = new Node3D { Position = center };
        var body = new StaticBody3D();
        chunk.AddChild(body);
        var instances = new Dictionary<string, List<Transform3D>>();
        var occluderVertices = new List<Vector3>();
        var occluderIndices = new List<int>();

        // Oclusor: um quadrilátero vertical na face de trás da parede (dentro da rocha), nunca nas passagens.
        void AddOccluder(Vector3 from, Vector3 to)
        {
            int first = occluderVertices.Count;
            occluderVertices.Add(from);
            occluderVertices.Add(to);
            occluderVertices.Add(to + Vector3.Up * CorridorHeight);
            occluderVertices.Add(from + Vector3.Up * CorridorHeight);
            occluderIndices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        void AddInstance(string name, Transform3D transform)
        {
            if (!instances.TryGetValue(name, out var list)) instances[name] = list = new List<Transform3D>();
            list.Add(transform);
        }

        void AddBox(Shape3D shape, Transform3D transform)
        {
            uint owner = body.CreateShapeOwner(body);
            body.ShapeOwnerSetTransform(owner, transform);
            body.ShapeOwnerAddShape(owner, shape);
        }

        for (int y = cy; y < Mathf.Min(cy + ChunkCells, layout.Height); y++)
            for (int x = cx; x < Mathf.Min(cx + ChunkCells, layout.Width); x++)
            {
                if (layout.RoomAt(x, y) >= 0) continue;
                int mask = layout.MaskAt(x, y);
                var local = CellToWorld(layout, x, y) - center;
                ulong hash = new DeterministicRandom(layout.Seed ^ (ulong)layout.Index(x, y)).NextULong();

                var (name, quarters) = ModuleFor(mask);
                AddInstance($"{name}_{((hash & 1) == 0 ? "a" : "b")}",
                    new Transform3D(new Basis(Vector3.Up, -quarters * Mathf.Pi / 2), local));

                int closedSide = 0;
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    var basis = new Basis(Vector3.Up, -quarter * Mathf.Pi / 2);
                    Transform3D At(float px, float pz) => new(basis, local + basis * new Vector3(px, CorridorHeight / 2, pz));
                    Vector3 Floor(float px, float pz) => local + basis * new Vector3(px, 0, pz);
                    const float back = HalfWidth + WallThickness, edge = 5f;
                    if ((mask & (1 << quarter)) != 0)
                    {
                        AddBox(shapes.Arm, At(-HalfWidth - WallThickness / 2, -3.75f));
                        AddBox(shapes.Arm, At(HalfWidth + WallThickness / 2, -3.75f));
                        AddOccluder(Floor(-back, -back), Floor(-back, -edge));
                        AddOccluder(Floor(back, -back), Floor(back, -edge));
                    }
                    else
                    {
                        AddBox(shapes.Closed, At(0, -HalfWidth - WallThickness / 2));
                        AddOccluder(Floor(-back, -back), Floor(back, -back));
                        closedSide = 1 << quarter;
                    }
                }

                // Adereços: o tipo mais comum muda de região para região.
                if (closedSide != 0 && (hash >> 20) % 9 == 0)
                {
                    var (px, py) = Dir.Step(closedSide);
                    var facing = new Vector3(-px, 0, -py);
                    int region = RegionOf(layout, center + local);
                    string prop = (hash >> 28) % 12 == 0 ? "prop_idol"
                        : (hash >> 32) % 4 == 0 ? Props[(hash >> 40) % 3]
                        : Props[region % 3];
                    AddInstance(prop, new Transform3D(Basis.LookingAt(-facing, Vector3.Up), local - facing * (HalfWidth + 0.05f)));
                }

                // Baú no fundo de metade dos becos, de frente para a saída.
                if (chests != null && System.Numerics.BitOperations.PopCount((uint)mask) == 1 && (hash >> 44) % 2 == 0)
                {
                    var (ox, oy) = Dir.Step(mask);
                    var open = new Vector3(ox, 0, oy);
                    chests.Add((center + local - open * 1.6f, Mathf.Atan2(-open.X, -open.Z), hash));
                }

                // Uma luminária a cada ~7 células, sempre encostada numa parede.
                if (closedSide != 0 && (hash >> 8) % 7 == 0)
                {
                    var (dx, dy) = Dir.Step(closedSide);
                    var inward = new Vector3(-dx, 0, -dy);
                    var position = local - inward * (HalfWidth + 0.1f) + new Vector3(0, 2.8f, 0);
                    AddInstance("wall_lamp", new Transform3D(Basis.LookingAt(-inward, Vector3.Up), position));
                    lampAnchors.Add(center + position + inward * 0.7f + new Vector3(0, 0.4f, 0));
                }
            }

        foreach (var (name, transforms) in instances)
        {
            var multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = AssetLibrary.GetMesh(name),
                InstanceCount = transforms.Count,
            };
            for (int i = 0; i < transforms.Count; i++) multimesh.SetInstanceTransform(i, transforms[i]);
            chunk.AddChild(new MultiMeshInstance3D { Multimesh = multimesh, VisibilityRangeEnd = VisibleDistance });
        }

        if (occluderVertices.Count > 0)
        {
            var occluder = new ArrayOccluder3D();
            occluder.SetArrays(occluderVertices.ToArray(), occluderIndices.ToArray());
            chunk.AddChild(new OccluderInstance3D { Occluder = occluder });
        }

        if (instances.Count == 0) chunk.Free();
        else root.AddChild(chunk);
    }

    private static void AddArena(Node3D root, MazeLayout layout, Room room)
    {
        var arena = RoomFactory.Create("boss_arena", room.Size * layout.Config.CellSize);
        arena.Name = $"Arena{room.BossId}";
        arena.Position = CellToWorld(layout, room.CenterX, room.CenterY);
        arena.SetMeta("boss_id", room.BossId);

        // Uma luz forte de cima, com sombra, recorta o boss; os cantos só sugerem a sala.
        var top = RoomFactory.Light(new Vector3(0, 9, 0), RegionColors[room.BossId % RegionColors.Length], 42, 3.6f, true);
        top.LightVolumetricFogEnergy = 0.35f; // sala grande: névoa forte demais apaga o boss
        arena.AddChild(top);
        foreach (var corner in new[] { new Vector3(-22, 5, 0), new Vector3(22, 5, 0), new Vector3(0, 5, -22), new Vector3(0, 5, 22) })
        {
            var brazier = RoomFactory.Light(corner, new Color("ff8a3c"), 22, 1.6f);
            Flicker.Add(brazier, 0.1f);
            arena.AddChild(brazier);
        }

        // Bosses prontos são criados pelo WorldManager; os outros têm um marcador provisório.
        if (Bosses.All[room.BossId].Implemented)
        {
            root.AddChild(arena);
            return;
        }
        var marker = new MeshInstance3D
        {
            Position = new Vector3(0, 3, 0),
            Mesh = new SphereMesh { Radius = 1.2f, Height = 3.4f, RadialSegments = 6, Rings = 2 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color("1a0f24"),
                EmissionEnabled = true,
                Emission = new Color("d0306a"),
                EmissionEnergyMultiplier = 0.8f,
            },
        };
        marker.AddChild(new Label3D
        {
            Text = $"{Bosses.All[room.BossId].Name}, {Bosses.All[room.BossId].Title}\n(ainda não criado: K para derrotar)",
            Position = new Vector3(0, 2.6f, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 96,
            PixelSize = 0.006f,
        });
        arena.AddChild(marker);
        root.AddChild(arena);
    }
}
