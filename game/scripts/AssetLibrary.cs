using System;
using System.Collections.Generic;
using Godot;

namespace Labirinto;

/// <summary>
/// Carrega as malhas dos GLB gerados pelo asset-studio e troca seus materiais
/// por materiais compartilhados, um por nome.
/// </summary>
public static class AssetLibrary
{
    private static readonly Dictionary<string, Mesh> Meshes = new();
    private static readonly Dictionary<string, Shape3D> Trimeshes = new();
    private static readonly Dictionary<string, Material> Materials = new();

    public static Mesh GetMesh(string name)
    {
        if (Meshes.TryGetValue(name, out var cached)) return cached;
        var scene = GD.Load<PackedScene>($"res://assets/models/{name}.glb")
            ?? throw new InvalidOperationException($"Modelo ausente: {name}.glb (rode 'npm run build' em asset-studio)");
        var root = scene.Instantiate();
        var mesh = FindMesh(root) ?? throw new InvalidOperationException($"{name}.glb não contém malha");
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            mesh.SurfaceSetMaterial(i, GetMaterial(mesh.SurfaceGetMaterial(i)?.ResourceName ?? "rock"));
        root.Free();
        return Meshes[name] = mesh;
    }

    /// <summary>Colisão exata da malha, usada nas salas (gruta e arenas).</summary>
    public static Shape3D GetTrimesh(string name)
    {
        if (Trimeshes.TryGetValue(name, out var cached)) return cached;
        var shape = GetMesh(name).CreateTrimeshShape();
        shape.BackfaceCollision = true;
        return Trimeshes[name] = shape;
    }

    private static Mesh? FindMesh(Node node)
    {
        if (node is MeshInstance3D instance) return instance.Mesh;
        foreach (var child in node.GetChildren())
            if (FindMesh(child) is { } mesh) return mesh;
        return null;
    }

    private static ShaderMaterial? _stone;

    /// <summary>Material único de toda a pedra do mundo.</summary>
    public static ShaderMaterial Stone
    {
        get
        {
            if (_stone != null) return _stone;
            _stone = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/stone.gdshader") };
            _stone.SetShaderParameter("stone_tex", GD.Load<Texture2D>("res://assets/textures/stone.png"));
            _stone.SetShaderParameter("ground_tex", GD.Load<Texture2D>("res://assets/textures/ground.png"));
            return _stone;
        }
    }

    private static Material GetMaterial(string name)
    {
        if (name == "rock") return Stone;
        if (Materials.TryGetValue(name, out var cached)) return cached;
        var material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.9f, ResourceName = name };
        switch (name)
        {
            case "metal":
                material.Metallic = 0.7f;
                material.Roughness = 0.45f;
                break;
            case "skin":
                material.Roughness = 0.7f;
                material.RimEnabled = true;
                material.Rim = 0.6f;
                break;
            case "eye":
                Glow(material, new Color("ffd83a"));
                break;
            case "crystal_green":
                Glow(material, new Color("3dffa0"));
                break;
            case "crystal_amber":
                Glow(material, new Color("ffa02e"));
                break;
            case "crystal_purple":
                Glow(material, new Color("8a4dff"));
                break;
        }
        return Materials[name] = material;
    }

    private static void Glow(StandardMaterial3D material, Color color)
    {
        material.EmissionEnabled = true;
        material.Emission = color;
        material.EmissionEnergyMultiplier = 1.8f;
    }
}
