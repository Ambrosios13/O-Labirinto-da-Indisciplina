using System;
using System.Collections.Generic;
using Godot;
using Labirinto.Combat;

namespace Labirinto;

/// <summary>
/// O Colecionador (a Ganância). Chove moedas do teto, chama esqueletos cobradores,
/// gira o saco de tesouros em volta e, quando a garra acerta, rouba um curativo.
/// </summary>
public partial class Colecionador : Boss
{
    protected override BossBody Body { get; } = new("colecionador", 1.1f, new Vector3(0, 1.15f, -0.35f), new Vector3(0.7f, 1.0f, -0.1f), 0.35f, 1.0f, 3.0f, new Color("ffd040"));
    protected override float Speed => 3.4f;
    protected override float KeepDistance => 3;
    private readonly List<Enemy> _minions = new();
    private int _summons;

    /// <summary>A garra acertou: o mundo tira um curativo do inventário.</summary>
    public event Action? Stole;

    protected override BossAttack? Choose(float distance, float roll)
    {
        _minions.RemoveAll(m => !IsInstanceValid(m) || m.Dead);
        if (distance < 4) return roll < 0.45f ? Bosses.Grab : roll < 0.75f ? Bosses.Sack : Bosses.CoinRain;
        if (_minions.Count < 2 && roll < 0.3f) return Bosses.Collect;
        return roll < 0.6f ? Bosses.CoinRain : null;
    }

    protected override void Prepare()
    {
        if (Attack == Bosses.CoinRain || Attack == Bosses.Collect) Telegraph.ShowSector(3, 360);
        else base.Prepare();
    }

    protected override void Release()
    {
        if (Attack == Bosses.CoinRain)
        {
            int count = Enraged ? 12 : 8;
            var coin = AssetLibrary.GetMesh("colecionador_coin");
            for (int i = 0; i < count; i++)
            {
                var at = i == 0 ? Player.GlobalPosition : Player.GlobalPosition + new Vector3(Random.RandfRange(-6, 6), 0, Random.RandfRange(-6, 6));
                Add(new DelayedBlast { Player = Player, Position = InArena(at) with { Y = Home.Y - 0.35f }, Radius = Attack.Reach, Delay = 1 + i * 0.06f, Damage = Attack.Damage, Color = new Color("ffd040"), Falling = coin });
            }
            Sfx.Play(Arena, "pickup", GlobalPosition, -2);
        }
        else if (Attack == Bosses.Collect && World != null)
        {
            // Cobradores: esqueletos que saem do chão em volta.
            int count = Enraged ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                var at = InArena(GlobalPosition + Vector3.Forward.Rotated(Vector3.Up, Random.Randf() * Mathf.Tau) * 4) with { Y = Home.Y };
                Effects.Burst(Arena, at + Vector3.Up * 0.5f, new Color("e8e0c4"), 30, 5);
                _minions.Add(World.Enemies.Spawn(at, -5000 - _summons++, EnemyKind.Skeleton));
            }
            Sfx.Play(Arena, "rattle", GlobalPosition, 6);
        }
        else if (Attack == Bosses.Sack)
        {
            Sfx.Play(Arena, "slam", GlobalPosition, 8);
            Effects.Burst(Arena, GlobalPosition + Vector3.Up * 0.4f, new Color("ffd040"), 40, 8);
        }
    }

    protected override void Act(float dt, ref Vector3 move)
    {
        if (Attack == Bosses.Grab)
        {
            move = Forward * 5;
            if (Strike() == HitOutcome.Hit) Stole?.Invoke();
        }
        else if (Attack == Bosses.Sack) Strike();
    }

    protected override void Cleanup()
    {
        foreach (var minion in _minions) if (IsInstanceValid(minion)) minion.QueueFree();
        _minions.Clear();
    }

    protected override void Pose(ref BossPose pose, float progress)
    {
        pose.Lean += 0.3f; // corcunda sob o saco
        pose.Head -= 0.25f;
        if (Attack == Bosses.Sack && State == Phase.Active) { pose.Twist = progress * Mathf.Tau; pose.ArmLeft = pose.ArmRight = 1.5f; pose.Spread = 1.3f; pose.Sharpness = 30; }
        if (Attack == Bosses.Grab && State == Phase.Active) { pose.ArmRight = 1.7f; pose.Lean = 0.6f; pose.Sharpness = 40; }
        if (Attack == Bosses.CoinRain && State == Phase.Windup) { pose.ArmLeft = pose.ArmRight = 3; pose.Head = -0.6f; }
        if (Attack == Bosses.Collect && State == Phase.Windup) { pose.ArmLeft = pose.ArmRight = 2.2f; pose.Spread = 0.9f; }
    }
}
