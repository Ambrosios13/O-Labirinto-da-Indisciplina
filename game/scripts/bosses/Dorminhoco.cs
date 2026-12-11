using Godot;

namespace Labirinto;

/// <summary>
/// O Dorminhoco (a Preguiça). O ronco solta ondas de choque em anel (atravesse rolando); o bocejo
/// deixa uma nuvem que deixa tudo lento; enrola-se e rola pela arena. Às vezes cochila: aí está exposto.
/// </summary>
public partial class Dorminhoco : Boss
{
    protected override BossBody Body { get; } = new("dorminhoco", 0.9f, new Vector3(0, 1.6f, -0.2f), new Vector3(1.1f, 1.2f, 0), 0.6f, 1.7f, 3.2f, new Color("9fb0ff"));
    protected override float Speed => 1.8f;
    protected override float KeepDistance => 4;
    private int _waves;
    private Vector3 _roll;

    protected override BossAttack? Choose(float distance, float roll)
    {
        // Preguiça: depois de alguns golpes, tira um cochilo (a abertura para o jogador).
        if (!Enraged && Last != null && roll < 0.18f)
        {
            Stun(2.6f, true);
            Sfx.Play(Arena, "growl", GlobalPosition + Vector3.Up * 2, 2);
            return null;
        }
        if (distance < 5.5f) return roll < 0.55f ? Bosses.Yawn : Bosses.RollOver;
        return roll < 0.55f ? Bosses.Snore : Bosses.RollOver;
    }

    protected override void Prepare()
    {
        if (Attack == Bosses.RollOver) Telegraph.ShowLane(3.4f, 22);
        else if (Attack == Bosses.Snore) Telegraph.ShowSector(3, 360);
        else base.Prepare();
    }

    protected override void Release()
    {
        _waves = 0;
        _roll = Forward;
        if (Attack == Bosses.Yawn)
        {
            Add(new Puddle { Player = Player, Position = GlobalPosition with { Y = Home.Y - 0.35f }, Radius = 10, Duration = 6, SlowTo = 0.45f, Cloud = true, Color = new Color("b4a8e8") });
            Strike();
            Sfx.Play(Arena, "roar", GlobalPosition, 2);
        }
    }

    protected override void Act(float dt, ref Vector3 move)
    {
        if (Attack == Bosses.Snore)
        {
            float gap = Enraged ? 0.45f : 0.7f;
            int count = Enraged ? 4 : 3;
            if (_waves < count && T >= _waves * gap)
            {
                _waves++;
                Add(new Shockwave { Player = Player, Position = GlobalPosition with { Y = Home.Y - 0.3f }, Damage = Attack.Damage, Speed = 9, MaxRadius = Attack.Reach });
                Sfx.Play(Arena, "slam", GlobalPosition, 6);
                Player.Shake(0.2f);
            }
        }
        else if (Attack == Bosses.RollOver)
        {
            move = _roll * 15;
            Strike();
            if (T > 0.15f && IsOnWall())
            {
                Sfx.Play(Arena, "slam", GlobalPosition, 8);
                Effects.Burst(Arena, GlobalPosition + Vector3.Up, new Color("b0a890"), 50, 8);
                Player.Shake(0.4f);
                Stun(2.2f, true);
            }
        }
    }

    protected override void Pose(ref BossPose pose, float progress)
    {
        if (Attack == Bosses.RollOver && State == Phase.Active) { pose.Spin = -14; pose.Lean = 1.2f; pose.ArmLeft = pose.ArmRight = 2.4f; pose.Offset = new Vector3(0, -0.2f, 0); }
        else if (Attack == Bosses.RollOver && State == Phase.Windup) { pose.Lean = 0.9f * progress; pose.ArmLeft = pose.ArmRight = 2.4f; }
        else if (Attack == Bosses.Snore && State is Phase.Windup or Phase.Active) { pose.Head = -0.6f; pose.Lean = -0.35f; pose.ArmLeft = pose.ArmRight = 0.2f; pose.Offset = new Vector3(0, Mathf.Sin(T * 9) * 0.08f, 0); }
        else if (Attack == Bosses.Yawn && State == Phase.Windup) { pose.Head = -0.8f; pose.ArmLeft = pose.ArmRight = 2.8f; pose.Spread = 0.6f; }
        else if (State == Phase.Stunned) { pose.Head = 0.9f; pose.Lean = 0.25f; pose.Offset = new Vector3(0, -0.25f + Mathf.Sin(T * 2) * 0.05f, 0); pose.Twist = 0; }
        pose.Spread += 0.3f;
        pose.Step *= 0.6f; // passos curtos e pesados
    }
}
