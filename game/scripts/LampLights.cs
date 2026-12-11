using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Labirinto;

/// <summary>
/// Há centenas de luminárias no mapa, mas só um punhado de luzes reais. Cada luz fica presa a uma
/// luminária; quando outra fica bem mais perto, a luz apaga, muda de lugar apagada e reacende.
/// As duas mais próximas do jogador fazem sombra.
/// </summary>
public partial class LampLights : Node3D
{
    private const int Count = 12, ShadowCasters = 2;
    private const float Energy = 1.5f, FadeSpeed = 4f; // ~0,25 s para apagar ou acender
    /// <summary>Histerese: uma luminária acesa só perde a vez para outra 20% mais perto.</summary>
    private const float Keep = 1.2f;
    private static readonly Color Fire = new("ff9445");

    private sealed class Slot
    {
        public OmniLight3D Light = null!;
        public Flicker Flicker = null!;
        public int Anchor = -1, Next = -1;
    }

    private readonly List<Slot> _slots = new();
    private List<Vector3> _anchors = new();
    private double _cooldown;

    public Node3D? Target { get; set; }

    public override void _Ready()
    {
        for (int i = 0; i < Count; i++)
        {
            var light = RoomFactory.Light(Vector3.Zero, Fire, 10, Energy);
            light.Visible = false;
            var flicker = new Flicker { Amount = 0.1f, Fade = 0 };
            light.AddChild(flicker);
            AddChild(light);
            _slots.Add(new Slot { Light = light, Flicker = flicker });
        }
    }

    public void SetAnchors(List<Vector3> anchors)
    {
        _anchors = anchors;
        _cooldown = 0;
        // Mapa novo: tudo apaga de uma vez (os índices antigos não valem mais).
        foreach (var slot in _slots)
        {
            slot.Anchor = slot.Next = -1;
            slot.Flicker.Fade = 0;
            slot.Light.Visible = false;
        }
    }

    public override void _Process(double delta)
    {
        if (Target == null) return;
        if ((_cooldown -= delta) <= 0)
        {
            _cooldown = 0.3;
            Assign(Target.GlobalPosition);
        }
        float step = (float)delta * FadeSpeed;
        foreach (var slot in _slots)
        {
            bool leaving = slot.Next != slot.Anchor;
            slot.Flicker.Fade = Mathf.MoveToward(slot.Flicker.Fade, leaving || slot.Anchor < 0 ? 0 : 1, step);
            if (leaving && slot.Flicker.Fade <= 0)
            {
                // Apagada: só agora muda de lugar.
                slot.Anchor = slot.Next;
                if (slot.Anchor >= 0) slot.Light.Position = _anchors[slot.Anchor];
            }
            slot.Light.Visible = slot.Anchor >= 0 && (slot.Flicker.Fade > 0 || !leaving);
        }
    }

    private void Assign(Vector3 from)
    {
        if (_anchors.Count == 0) return;
        var ranked = Enumerable.Range(0, _anchors.Count)
            .OrderBy(i => _anchors[i].DistanceSquaredTo(from)).Take(Count + 4).ToList();
        float limit = _anchors[ranked[Mathf.Min(Count, ranked.Count) - 1]].DistanceTo(from) * Keep;
        var wanted = ranked.Take(Count).ToHashSet();

        // Mantém as acesas que ainda estão perto o bastante; libera as outras.
        var kept = new HashSet<int>();
        foreach (var slot in _slots)
        {
            int target = slot.Next;
            if (target >= 0 && (wanted.Contains(target) || _anchors[target].DistanceTo(from) <= limit) && kept.Add(target)) continue;
            slot.Next = -1;
        }
        // Luminárias novas vão para os slots livres.
        var free = _slots.Where(s => s.Next < 0).GetEnumerator();
        foreach (int anchor in ranked.Take(Count))
        {
            if (kept.Contains(anchor)) continue;
            if (!free.MoveNext()) break;
            free.Current.Next = anchor;
        }

        // Sombra nas duas acesas mais próximas.
        var casters = _slots.Where(s => s.Anchor >= 0 && s.Anchor == s.Next)
            .OrderBy(s => _anchors[s.Anchor].DistanceSquaredTo(from)).Take(ShadowCasters).ToHashSet();
        foreach (var slot in _slots) slot.Light.ShadowEnabled = casters.Contains(slot);
    }
}
