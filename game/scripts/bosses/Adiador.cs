using Godot;

namespace Labirinto;

/// <summary>
/// O Adiador (a Procrastinação). Deixa tudo para depois: marca o chão e as marcas explodem mais tarde.
/// Foge quando o jogador chega perto (some e reaparece longe). Perto demais, corta com o ponteiro.
/// </summary>
public partial class Adiador : Boss
{
    protected override BossBody Body { get; } = new("adiador", 1.35f, new Vector3(0, 1.25f, 0), new Vector3(0.55f, 1.1f, 0), 0.25f, 0.8f, 3.2f, new Color("e0b060"));
    protected override float Speed => 3.2f;
    protected override float KeepDistance => 9;
    private float _blink = 4;

    protected override BossAttack? Choose(float distance, float roll)
    {
        if (distance < 4.5f && roll < 0.55f) return Bosses.Hand;
        if (distance > 20) return null;
        return roll < (Enraged ? 0.45f : 0.7f) ? Bosses.Clock : Bosses.Sand;
    }

    protected override void Think(float dt, ref Vector3 move)
    {
        // Encurralado: some e reaparece do outro lado da arena.
        if ((_blink -= dt) > 0 || Distance > 4.5f) return;
        _blink = Enraged ? 4 : 6;
        var away = (GlobalPosition - Player.GlobalPosition) with { Y = 0 };
        Teleport(Player.GlobalPosition + away.Normalized().Rotated(Vector3.Up, Random.RandfRange(-0.8f, 0.8f)) * 16);
        Sfx.Play(Arena, "rattle", GlobalPosition, 4); // tique-taque
    }

    protected override void Prepare()
    {
        if (Attack == Bosses.Hand) base.Prepare();
    }

    protected override void Act(float dt, ref Vector3 move)
    {
        if (Attack == Bosses.Hand) Strike();
    }

    protected override void Release()
    {
        if (Attack == Bosses.Clock)
        {
            // Onde o jogador está, onde vai estar e mais alguns pontos em volta.
            float delay = Enraged ? 1.2f : 1.6f;
            Blast(Player.GlobalPosition, delay);
            Blast(Player.GlobalPosition + (Player.Velocity with { Y = 0 }) * 1.1f, delay + 0.2f);
            int extra = Enraged ? 4 : 2;
            for (int i = 0; i < extra; i++)
                Blast(Player.GlobalPosition + new Vector3(Random.RandfRange(-5, 5), 0, Random.RandfRange(-5, 5)), delay + 0.35f + i * 0.15f);
        }
        else if (Attack == Bosses.Sand)
        {
            // Uma fila de areia que avança até passar do jogador.
            var dir = ToPlayer.Normalized();
            for (int i = 1; i <= 9; i++) Blast(GlobalPosition + dir * i * 2.4f, 0.9f + i * 0.13f, Bosses.Sand.Reach);
            if (Enraged)
                for (int i = 0; i < 8; i++) Blast(GlobalPosition + Vector3.Forward.Rotated(Vector3.Up, i * Mathf.Tau / 8) * 6, 1.3f, Bosses.Sand.Reach);
        }
    }

    private void Blast(Vector3 at, float delay, float? radius = null) => Add(new DelayedBlast
    {
        Player = Player,
        Position = InArena(at) with { Y = Home.Y - 0.35f },
        Radius = radius ?? Attack.Reach,
        Delay = delay,
        Damage = Attack.Damage,
        Color = new Color("ffbf50"),
    });

    protected override void Pose(ref BossPose pose, float progress)
    {
        if (State == Phase.Windup && Attack != Bosses.Hand)
        {
            // Ergue a ampulheta (a cabeça) e gira os braços como ponteiros.
            pose.ArmLeft = 2.6f; pose.ArmRight = 0.6f + progress * 2; pose.Head = -0.4f; pose.Twist = progress * 0.6f;
        }
        else if (State == Phase.Active && Attack == Bosses.Hand)
        {
            pose.ArmRight = 1.5f; pose.Twist = Mathf.Lerp(0.9f, -0.9f, progress); pose.Sharpness = 40;
        }
        // Sempre um pouco curvado, como quem espera.
        pose.Lean += 0.12f;
    }
}
