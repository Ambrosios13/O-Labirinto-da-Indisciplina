using Godot;

namespace Labirinto;

/// <summary>Marca vermelha no chão que mostra onde o golpe vai cair; fica mais forte até o impacto.</summary>
public partial class Telegraph : MeshInstance3D
{
    private readonly StandardMaterial3D _material = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        AlbedoColor = new Color(1, 0.12f, 0.05f, 0),
    };

    /// <summary>Setor de círculo à frente (-Z). Com 360 graus, um disco inteiro.</summary>
    public void ShowSector(float radius, float degrees)
    {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 40;
        float arc = Mathf.DegToRad(degrees);
        Vector3 Point(int i)
        {
            float angle = -arc / 2 + arc * i / steps;
            return new Vector3(Mathf.Sin(angle) * radius, 0, -Mathf.Cos(angle) * radius);
        }
        for (int i = 0; i < steps; i++)
        {
            surface.AddVertex(Vector3.Zero);
            surface.AddVertex(Point(i));
            surface.AddVertex(Point(i + 1));
        }
        Present(surface.Commit());
    }

    /// <summary>Faixa à frente, para a investida.</summary>
    public void ShowLane(float width, float length) =>
        Present(new PlaneMesh { Size = new Vector2(width, length), CenterOffset = new Vector3(0, 0, -length / 2) });

    private void Present(Mesh mesh)
    {
        Mesh = mesh;
        MaterialOverride = _material;
        CastShadow = ShadowCastingSetting.Off;
        Visible = true;
    }

    public void SetProgress(float progress) =>
        _material.AlbedoColor = new Color(1, 0.12f + (progress > 0.82f ? 0.5f : 0), 0.05f, 0.12f + 0.4f * Mathf.Clamp(progress, 0, 1));
}
