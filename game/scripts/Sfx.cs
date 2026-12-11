using System;
using System.Collections.Generic;
using Godot;

namespace Labirinto;

/// <summary>Todos os sons são sintetizados em código; não há arquivos de áudio.</summary>
public static class Sfx
{
    private const int Rate = 22050;
    private static readonly Dictionary<string, AudioStreamWav> Cache = new();
    private static readonly Random Noise = new(5);

    public static AudioStreamWav Get(string name)
    {
        if (Cache.TryGetValue(name, out var cached)) return cached;
        float low = 0;
        float White() => (float)(Noise.NextDouble() * 2 - 1);
        float Low(float amount) => low += (White() - low) * amount;
        static float Sin(float hz, float t) => MathF.Sin(MathF.Tau * hz * t);
        static float Saw(float hz, float t) => 2 * (hz * t - MathF.Floor(hz * t + 0.5f));
        static float Fall(float t, float speed) => MathF.Exp(-t * speed);

        var (length, wave) = name switch
        {
            "swing" => (0.22f, (Func<float, float>)(t => Low(0.12f + t * 1.6f) * MathF.Sin(MathF.PI * t / 0.22f) * 1.1f)),
            "swing_heavy" => (0.34f, t => Low(0.06f + t * 0.7f) * MathF.Sin(MathF.PI * t / 0.34f) * 1.6f),
            "hit" => (0.3f, t => Sin(90 - t * 120, t) * Fall(t, 12) + Low(0.45f) * Fall(t, 28) * 1.2f),
            "block" => (0.3f, t => (Sin(430, t) + Sin(712, t) * 0.7f) * Fall(t, 16) * 0.5f + White() * Fall(t, 60) * 0.6f),
            "parry" => (0.7f, t => (Sin(1240, t) + Sin(1873, t) * 0.6f + Sin(2510, t) * 0.3f) * Fall(t, 6) * 0.45f + White() * Fall(t, 90)),
            "hurt" => (0.35f, t => (Saw(140 - t * 170, t) * 0.5f + Low(0.3f)) * Fall(t, 10)),
            "dodge" => (0.25f, t => Low(0.05f) * MathF.Sin(MathF.PI * t / 0.25f) * 2),
            "step" => (0.12f, t => Low(0.09f) * Fall(t, 38) * 1.6f),
            "growl" => (0.55f, t => (Saw(78 + Sin(23, t) * 14, t) * 0.55f + Low(0.15f)) * MathF.Sin(MathF.PI * t / 0.55f)),
            "alert" => (0.4f, t => Saw(210 + t * 420 + Sin(31, t) * 30, t) * 0.4f * MathF.Sin(MathF.PI * t / 0.4f)),
            "roar" => (1.3f, t => (Saw(58 + Sin(17, t) * 11 + t * 18, t) * 0.8f + Saw(87, t) * 0.3f + Low(0.22f)) * MathF.Sin(MathF.PI * t / 1.3f)),
            "slam" => (0.8f, t => Sin(55 - t * 30, t) * Fall(t, 5) * 1.3f + Low(0.2f) * Fall(t, 7) * 2),
            "pickup" => (1.6f, t => (Sin(523, t) + Sin(659, t) * 0.8f + Sin(784, t) * 0.6f + Sin(1046, t) * 0.4f) * Fall(t, 2.2f) * 0.35f),
            // Voz do goblin: sílabas curtas em tons que sobem e descem.
            "babble" => (0.62f, t => Saw(250 + 90 * MathF.Sin((int)(t / 0.1f) * 2.3f) + Sin(28, t) * 25, t) * 0.28f * MathF.Abs(MathF.Sin(MathF.PI * t / 0.1f))),
            // Cantoria: cinco notas de uma melodia torta.
            "sing" => (1.5f, t =>
            {
                float[] notes = { 294, 349, 330, 440, 392 };
                int i = Math.Min((int)(t / 0.3f), notes.Length - 1);
                float into = t - i * 0.3f;
                return (Sin(notes[i], t) + Sin(notes[i] * 2, t) * 0.25f + Sin(6, t) * 0.05f) * 0.3f * MathF.Sin(MathF.PI * Math.Min(into / 0.3f, 1));
            }),
            "clang" => (0.9f, t => (Sin(1568, t) * 0.5f + Sin(2349, t) * 0.35f + Sin(3136, t) * 0.2f) * Fall(t, 4) * 0.5f + White() * Fall(t, 50) * 0.5f),
            "bone" => (0.22f, t => (White() * 0.6f + Sin(1800, t) * 0.5f + Sin(2600, t) * 0.3f) * Fall(t, 28)),
            "rattle" => (0.5f, t => White() * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.Tau * 14 * t)), 8) * 0.8f * Fall(t, 3)),
            "bone_die" => (0.8f, t => (White() * 0.5f + Sin(900 + (int)(t * 20) % 3 * 400, t) * 0.3f) * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.Tau * 9 * t)), 6) * Fall(t, 3.5f)),
            "die" => (0.7f, t => (Saw(240 - t * 260, t) * 0.4f + Low(0.2f)) * Fall(t, 4.5f)),
            // Zumbido de caverna, em laço: frequências inteiras num trecho de 4 s não deixam emenda.
            "drone" => (4f, t => (Sin(48, t) * 0.5f + Sin(72.25f, t) * 0.25f + Sin(96.5f, t) * 0.12f) * (0.7f + 0.3f * Sin(0.25f, t))),
            _ => throw new ArgumentException($"Som desconhecido: {name}"),
        };

        int samples = (int)(length * Rate);
        var data = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            short value = (short)(Math.Clamp(wave((float)i / Rate), -1f, 1f) * 26000);
            data[i * 2] = (byte)value;
            data[i * 2 + 1] = (byte)(value >> 8);
        }
        var stream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = data };
        if (name == "drone")
        {
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            stream.LoopEnd = samples;
        }
        return Cache[name] = stream;
    }

    /// <summary>Toca uma vez e se remove. Com posição, o som vem daquele ponto do mundo.</summary>
    public static void Play(Node parent, string name, Vector3? at = null, float volumeDb = -6)
    {
        float pitch = 0.92f + GD.Randf() * 0.16f;
        if (at is { } position)
        {
            var player = new AudioStreamPlayer3D { Stream = Get(name), VolumeDb = volumeDb, PitchScale = pitch, UnitSize = 8, MaxDistance = 45 };
            parent.AddChild(player);
            player.GlobalPosition = position;
            player.Finished += player.QueueFree;
            player.Play();
        }
        else
        {
            var player = new AudioStreamPlayer { Stream = Get(name), VolumeDb = volumeDb, PitchScale = pitch };
            parent.AddChild(player);
            player.Finished += player.QueueFree;
            player.Play();
        }
    }
}
