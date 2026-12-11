using Godot;

namespace Labirinto;

/// <summary>Monta uma sala (malha, colisão e molduras dos quatro portais).</summary>
public static class RoomFactory
{
    public static Node3D Create(string modelName, float size)
    {
        var room = new Node3D();
        room.AddChild(new MeshInstance3D { Mesh = AssetLibrary.GetMesh(modelName) });

        var body = new StaticBody3D();
        body.AddChild(new CollisionShape3D { Shape = AssetLibrary.GetTrimesh(modelName) });
        room.AddChild(body);

        for (int quarter = 0; quarter < 4; quarter++)
        {
            float angle = -quarter * Mathf.Pi / 2;
            room.AddChild(new MeshInstance3D
            {
                Mesh = AssetLibrary.GetMesh("portal"),
                Position = new Vector3(0, 0, -size / 2).Rotated(Vector3.Up, angle),
                Rotation = new Vector3(0, angle, 0),
            });
        }
        return room;
    }

    public static OmniLight3D Light(Vector3 position, Color color, float range, float energy, bool shadows = false) => new()
    {
        Position = position,
        LightColor = color,
        OmniRange = range,
        LightEnergy = energy,
        ShadowEnabled = shadows,
        ShadowBias = 0.06f,
        ShadowNormalBias = 1.5f,
        DistanceFadeEnabled = true,
        DistanceFadeBegin = 90,
        DistanceFadeLength = 30,
    };
}
