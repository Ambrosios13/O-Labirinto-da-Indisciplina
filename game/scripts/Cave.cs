using Godot;

namespace Labirinto;

/// <summary>A gruta central. Pertence à camada persistente: nunca é destruída nas regenerações.</summary>
public partial class Cave : Node3D
{
    public static readonly Vector3 SpawnPoint = new(0, 0.1f, 8);

    public override void _Ready()
    {
        AddChild(RoomFactory.Create("cave", 30));
        AddChild(RoomFactory.Light(new Vector3(0, 7, 0), new Color("6c7ee0"), 22, 1.8f, true));
        for (int quarter = 0; quarter < 4; quarter++)
        {
            var position = new Vector3(0, 3.6f, -13).Rotated(Vector3.Up, -quarter * Mathf.Pi / 2);
            {
            var torch = RoomFactory.Light(position, new Color("ff9a45"), 12, 1.7f);
            Flicker.Add(torch);
            AddChild(torch);
        }
        }
    }
}
