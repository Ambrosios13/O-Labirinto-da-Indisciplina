using Godot;

namespace Labirinto;

/// <summary>
/// O Devorador (a Gula). Inala e arrasta o jogador para a boca da barriga; quem chega perto leva uma
/// mordida. Cospe ácido que vira poça (fere e deixa lento). De perto, uma barrigada em volta.
/// </summary>
public partial class Devorador : Boss
{
    protected override BossBody Body { get; } = new("devorador", 0.95f, new Vector3(0, 1.75f, 0), new Vector3(1.2f, 1.35f, 0), 0.55f, 1.6f, 3.4f, new Color("a0d040"));
    protected override float Speed => 2.6f;
    protected override float KeepDistance => 3.4f;
    private const float BiteRange = 3.1f;

    protected override BossAttack? Choose(float distance, float roll)
    {
        if (distance < 4.6f) return roll < 0.6f ? Bosses.Belly : Bosses.Inhale;
        if (distance < 14) return roll < 0.5f ? Bosses.Inhale : Bosses.Spit;
        return Bosses.Spit;
    }

    protected override void Prepare()
    {
        if (Attack == Bosses.Spit) Telegraph.ShowSector(3, 50);
        else base.Prepare();
    }

    protected override void Release()
    {
        if (Attack == Bosses.Belly)
        {
            Sfx.Play(Arena, "slam", GlobalPosition, 8);
            Effects.Burst(Arena, GlobalPosition + Vector3.Up * 0.3f, new Color("a89070"), 50, 8);
            Player.Shake(0.4f);
        }
        if (Attack != Bosses.Spit) return;
        int count = Enraged ? 5 : 3;
        for (int i = 0; i < count; i++)
        {
            var target = Player.GlobalPosition + new Vector3(Random.RandfRange(-3.5f, 3.5f), 0, Random.RandfRange(-3.5f, 3.5f)) * (i == 0 ? 0 : 1);
            var origin = GlobalPosition + Vector3.Up * 2.2f + Forward;
            const float flight = 1.1f, gravity = 14;
            var velocity = (target - origin) / flight + Vector3.Up * gravity * flight / 2;
            Add(new Projectile
            {
                Player = Player,
                Position = origin,
                Velocity = velocity,
                Gravity = gravity,
                Radius = 0.4f,
                Damage = Bosses.Spit.Damage,
                Unblockable = true,
                Color = new Color("b6f04a"),
                Landed = at => Add(new Puddle { Player = Player, Position = at with { Y = Home.Y - 0.35f }, Radius = Bosses.Spit.Reach, Duration = 6, DamagePerSecond = 7 }),
            });
        }
        Sfx.Play(Arena, "growl", GlobalPosition, 4);
    }

    protected override void Act(float dt, ref Vector3 move)
    {
        if (Attack == Bosses.Belly) { Strike(); return; }
        if (Attack != Bosses.Inhale) return;
        // Sucção: arrasta quem estiver no cone; força maior quanto mais perto.
        var mouth = GlobalPosition + Forward * 1.2f;
        var toMouth = (mouth - Player.GlobalPosition) with { Y = 0 };
        bool inCone = Distance <= Attack.Reach && (-toMouth).Normalized().Dot(Forward) >= Mathf.Cos(Mathf.DegToRad(Attack.ArcDegrees / 2));
        if (inCone && !Player.Rolling) Player.Pull(toMouth.Normalized() * (6 + (Attack.Reach - Distance) * 0.35f) * (Enraged ? 1.25f : 1));
        if (Random.Randf() < 0.5f)
            Effects.Burst(Arena, Player.GlobalPosition.Lerp(mouth, Random.Randf()) + Vector3.Up * Random.RandfRange(0.5f, 2.5f), new Color("d8e8b0"), 1, 1);
        if (Distance < BiteRange && Strike() != null)
        {
            Sfx.Play(Arena, "slam", mouth, 8);
            Player.Shake(0.6f);
            Enter(Phase.Recover);
        }
    }

    protected override void Pose(ref BossPose pose, float progress)
    {
        if (Attack == Bosses.Inhale && State is Phase.Windup or Phase.Active)
        {
            // Abre os braços e joga a barriga para a frente.
            pose.ArmLeft = pose.ArmRight = 0.9f; pose.Spread = 1.1f; pose.Lean = -0.3f; pose.Head = -0.3f;
            if (State == Phase.Active) pose.Twist = Mathf.Sin(T * 30) * 0.04f;
        }
        else if (Attack == Bosses.Belly && State == Phase.Windup) { pose.Lean = -0.5f; pose.ArmLeft = pose.ArmRight = 2.5f; pose.Offset = new Vector3(0, 0.4f * progress, 0); }
        else if (Attack == Bosses.Belly && State == Phase.Active) { pose.Lean = 0.3f; pose.Offset = new Vector3(0, -0.2f, 0); pose.Sharpness = 40; }
        pose.Spread += 0.25f; // braços abertos pela barriga
    }
}
